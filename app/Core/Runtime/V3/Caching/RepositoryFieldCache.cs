using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Caching
{
    internal sealed class RepositoryFieldCache : IRepositoryFieldReader
    {
        private readonly object gate = new object();
        private readonly IOpenRepositorySource source;
        private readonly FieldCacheOptions options;
        private readonly CancellationToken jobCancellationToken;
        private readonly FieldCacheBudget sharedBudget;
        private readonly Dictionary<Guid, CacheEntry> entries = new Dictionary<Guid, CacheEntry>();
        private readonly Dictionary<Guid, InflightLoad> normalLoads = new Dictionary<Guid, InflightLoad>();
        private readonly Dictionary<Guid, InflightLoad> refreshLoads = new Dictionary<Guid, InflightLoad>();
        private readonly Dictionary<Guid, long> generations = new Dictionary<Guid, long>();
        private readonly LinkedList<Guid> recency = new LinkedList<Guid>();
        private long retainedBytes;

        public RepositoryFieldCache(
            IOpenRepositorySource source,
            FieldCacheOptions options = null,
            CancellationToken jobCancellationToken = default,
            FieldCacheBudget sharedBudget = null)
        {
            this.source = source ?? throw new ArgumentNullException(nameof(source));
            this.options = (options ?? FieldCacheOptions.Default).CloneAndValidate();
            this.jobCancellationToken = jobCancellationToken;
            this.sharedBudget = sharedBudget;
            Statistics = new FieldCacheStatistics(this.options.MemoryLimitBytes ?? sharedBudget?.LimitBytes);
        }

        public FieldCacheStatistics Statistics { get; }

        public ValueTask<IItemFields> ReadAsync(
            Guid itemId,
            ProviderItemLocator locator,
            FieldReadOptions readOptions,
            CancellationToken cancellationToken)
        {
            if (locator == null)
                throw new ArgumentNullException(nameof(locator));

            readOptions = readOptions ?? FieldReadOptions.Default;
            if (!options.Enabled || source.Capabilities?.FieldsResident == true || readOptions.CacheBehavior == FieldCacheBehavior.Bypass)
            {
                Statistics.RecordProviderLoad();
                return ReadDirectAsync(locator, cancellationToken);
            }

            Task<IItemFields> sharedTask;
            InflightLoad loadToStart = null;
            lock (gate)
            {
                if (readOptions.CacheBehavior == FieldCacheBehavior.Default && entries.TryGetValue(itemId, out var cached))
                {
                    if (sharedBudget == null || sharedBudget.IsActive(cached.Lease))
                    {
                        Touch(cached);
                        Statistics.RecordHit();
                        return new ValueTask<IItemFields>(cached.Value);
                    }

                    RemoveEntry(itemId, true);
                }

                if (readOptions.CacheBehavior == FieldCacheBehavior.Refresh)
                {
                    if (!refreshLoads.TryGetValue(itemId, out var refresh))
                    {
                        refresh = NewLoad(itemId, locator, NextGeneration(itemId), true);
                        refreshLoads.Add(itemId, refresh);
                        loadToStart = refresh;
                        Statistics.RecordMiss();
                    }
                    else
                    {
                        Statistics.RecordSharedLoad();
                    }

                    sharedTask = refresh.Completion.Task;
                }
                else if (refreshLoads.TryGetValue(itemId, out var activeRefresh))
                {
                    Statistics.RecordSharedLoad();
                    sharedTask = activeRefresh.Completion.Task;
                }
                else if (normalLoads.TryGetValue(itemId, out var normal))
                {
                    Statistics.RecordSharedLoad();
                    sharedTask = normal.Completion.Task;
                }
                else
                {
                    normal = NewLoad(itemId, locator, CurrentGeneration(itemId), false);
                    normalLoads.Add(itemId, normal);
                    loadToStart = normal;
                    Statistics.RecordMiss();
                    sharedTask = normal.Completion.Task;
                }
            }

            if (loadToStart != null)
                _ = LoadAsync(loadToStart);

            return new ValueTask<IItemFields>(WaitForCallerAsync(sharedTask, cancellationToken));
        }

        public void Clear()
        {
            lock (gate)
            {
                var keys = new HashSet<Guid>(entries.Keys);
                keys.UnionWith(normalLoads.Keys);
                keys.UnionWith(refreshLoads.Keys);
                foreach (var itemId in keys)
                    generations[itemId] = CurrentGeneration(itemId) + 1;
                foreach (var itemId in new List<Guid>(entries.Keys))
                    RemoveEntry(itemId, false);
                normalLoads.Clear();
                refreshLoads.Clear();
            }
        }

        public void Clear(Guid itemId)
        {
            lock (gate)
            {
                RemoveEntry(itemId, false);
                generations[itemId] = CurrentGeneration(itemId) + 1;
                normalLoads.Remove(itemId);
                refreshLoads.Remove(itemId);
            }
        }

        private async Task LoadAsync(InflightLoad load)
        {
            IReadOnlyList<FieldCacheLease> budgetEvictions = Array.Empty<FieldCacheLease>();
            try
            {
                Statistics.RecordProviderLoad();
                var value = await source.LoadFieldsAsync(load.Locator, jobCancellationToken).ConfigureAwait(false);
                if (value == null)
                    throw new InvalidOperationException($"Provider '{source.Identity?.ProviderName}' returned null fields for item '{load.ItemId:B}'.");

                lock (gate)
                {
                    RemoveInflight(load);
                    if (load.Generation == CurrentGeneration(load.ItemId))
                        budgetEvictions = Store(load.ItemId, value);
                }

                EvictBudgetVictims(budgetEvictions);

                load.Completion.TrySetResult(value);
            }
            catch (OperationCanceledException exception)
            {
                lock (gate)
                    RemoveInflight(load);
                load.Completion.TrySetCanceled(exception.CancellationToken);
            }
            catch (Exception exception)
            {
                lock (gate)
                    RemoveInflight(load);
                load.Completion.TrySetException(exception);
            }
        }

        private IReadOnlyList<FieldCacheLease> Store(Guid itemId, IItemFields value)
        {
            RemoveEntry(itemId, false);
            var weight = EstimateSize(value);
            var limit = options.MemoryLimitBytes;
            if ((limit.HasValue && weight > limit.Value) || (sharedBudget?.IsOversized(weight) ?? false))
            {
                Statistics.RecordOversizedValue();
                return Array.Empty<FieldCacheLease>();
            }

            var node = recency.AddFirst(itemId);
            var entry = new CacheEntry(value, weight, node);
            entries[itemId] = entry;
            retainedBytes += weight;
            Statistics.SetRetainedBytes(retainedBytes);

            while (limit.HasValue && retainedBytes > limit.Value && recency.Last != null)
                RemoveEntry(recency.Last.Value, true);

            if (!entries.TryGetValue(itemId, out entry))
                return Array.Empty<FieldCacheLease>();

            FieldCacheLease lease = null;
            var evictions = sharedBudget == null
                ? (IReadOnlyList<FieldCacheLease>)Array.Empty<FieldCacheLease>()
                : sharedBudget.Register(this, itemId, weight, out lease);
            entry.Lease = lease;
            return evictions;
        }

        private void Touch(CacheEntry entry)
        {
            recency.Remove(entry.Node);
            recency.AddFirst(entry.Node);
            sharedBudget?.Touch(entry.Lease);
        }

        private void RemoveEntry(Guid itemId, bool eviction)
        {
            if (!entries.TryGetValue(itemId, out var entry))
                return;

            entries.Remove(itemId);
            recency.Remove(entry.Node);
            sharedBudget?.Remove(entry.Lease);
            retainedBytes -= entry.Weight;
            Statistics.SetRetainedBytes(retainedBytes);
            if (eviction)
                Statistics.RecordEviction();
        }

        private InflightLoad NewLoad(Guid itemId, ProviderItemLocator locator, long generation, bool refresh)
        {
            return new InflightLoad(
                itemId,
                locator,
                generation,
                refresh,
                new TaskCompletionSource<IItemFields>(TaskCreationOptions.RunContinuationsAsynchronously));
        }

        private void RemoveInflight(InflightLoad load)
        {
            if (load.Refresh)
            {
                if (refreshLoads.TryGetValue(load.ItemId, out var current) && ReferenceEquals(current, load))
                    refreshLoads.Remove(load.ItemId);
            }
            else
            {
                if (normalLoads.TryGetValue(load.ItemId, out var current) && ReferenceEquals(current, load))
                    normalLoads.Remove(load.ItemId);
            }
        }

        private long NextGeneration(Guid itemId)
        {
            var generation = CurrentGeneration(itemId) + 1;
            generations[itemId] = generation;
            return generation;
        }

        private long CurrentGeneration(Guid itemId)
        {
            return generations.TryGetValue(itemId, out var generation) ? generation : 0;
        }

        private static void EvictBudgetVictims(IReadOnlyList<FieldCacheLease> victims)
        {
            if (victims == null)
                return;
            foreach (var victim in victims)
                victim.Owner.EvictFromSharedBudget(victim);
        }

        private void EvictFromSharedBudget(FieldCacheLease lease)
        {
            lock (gate)
            {
                if (entries.TryGetValue(lease.ItemId, out var entry) && ReferenceEquals(entry.Lease, lease))
                    RemoveEntry(lease.ItemId, true);
            }
        }

        private static async Task<IItemFields> WaitForCallerAsync(Task<IItemFields> sharedTask, CancellationToken cancellationToken)
        {
            if (!cancellationToken.CanBeCanceled)
                return await sharedTask.ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();
            var cancellation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (cancellationToken.Register(() => cancellation.TrySetResult(true)))
            {
                if (await Task.WhenAny(sharedTask, cancellation.Task).ConfigureAwait(false) != sharedTask)
                    throw new OperationCanceledException(cancellationToken);
            }

            return await sharedTask.ConfigureAwait(false);
        }

        private async ValueTask<IItemFields> ReadDirectAsync(
            ProviderItemLocator locator,
            CancellationToken cancellationToken)
        {
            var value = await source.LoadFieldsAsync(locator, cancellationToken).ConfigureAwait(false);
            return value ?? throw new InvalidOperationException(
                $"Provider '{source.Identity?.ProviderName}' returned null fields for locator '{locator}'.");
        }

        private static long EstimateSize(IItemFields fields)
        {
            const int dictionaryOverhead = 64;
            const int entryOverhead = 32;
            long size = 128;
            size += EstimateMap(fields.Shared, dictionaryOverhead, entryOverhead);
            foreach (var language in fields.Unversioned)
                size += StringSize(language.Key) + EstimateMap(language.Value, dictionaryOverhead, entryOverhead);
            foreach (var language in fields.Versioned)
            {
                size += StringSize(language.Key) + dictionaryOverhead;
                foreach (var version in language.Value)
                    size += StringSize(version.Key) + EstimateMap(version.Value, dictionaryOverhead, entryOverhead);
            }

            return size;
        }

        private static long EstimateMap(IReadOnlyDictionary<string, string> map, int dictionaryOverhead, int entryOverhead)
        {
            if (map == null)
                return 0;

            long size = dictionaryOverhead;
            foreach (var pair in map)
                size += entryOverhead + StringSize(pair.Key) + StringSize(pair.Value);
            return size;
        }

        private static long StringSize(string value) => value == null ? 0 : 24L + (value.Length * 2L);

        private sealed class CacheEntry
        {
            public CacheEntry(IItemFields value, long weight, LinkedListNode<Guid> node)
            {
                Value = value;
                Weight = weight;
                Node = node;
            }

            public IItemFields Value { get; }
            public long Weight { get; }
            public LinkedListNode<Guid> Node { get; }
            public FieldCacheLease Lease { get; set; }
        }

        private sealed class InflightLoad
        {
            public InflightLoad(Guid itemId, ProviderItemLocator locator, long generation, bool refresh, TaskCompletionSource<IItemFields> completion)
            {
                ItemId = itemId;
                Locator = locator;
                Generation = generation;
                Refresh = refresh;
                Completion = completion;
            }

            public Guid ItemId { get; }
            public ProviderItemLocator Locator { get; }
            public long Generation { get; }
            public bool Refresh { get; }
            public TaskCompletionSource<IItemFields> Completion { get; }
        }
    }
}
