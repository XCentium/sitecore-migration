using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Instructions
{
    internal sealed class PathContext : IPathContext
    {
        private readonly IItemRepository sourceRepository;
        private readonly IItemRepository targetRepository;
        private readonly Dictionary<Guid, ItemFieldSnapshot> sourceFieldCache = new Dictionary<Guid, ItemFieldSnapshot>();
        private readonly Dictionary<Guid, ItemFieldSnapshot> targetFieldCache = new Dictionary<Guid, ItemFieldSnapshot>();
        private IItem sourceItem;
        private IItem targetItem;
        private Guid? resolvedTargetSourceId;

        internal PathContext(RootSpec spec, IItemRepository sourceRepository, IItemRepository targetRepository, string rootPath = null)
        {
            if (spec == null)
                throw new ArgumentNullException(nameof(spec));

            this.sourceRepository = sourceRepository ?? throw new ArgumentNullException(nameof(sourceRepository));
            this.targetRepository = targetRepository;
            RootPath = rootPath ?? string.Empty;
            IncludeRoot = spec.IncludeRoot;
            IncludeChildren = spec.IncludeChildren;
            IncludeDescendants = spec.IncludeDescendants;
            EnableFieldCache = !spec.DisableFieldCache;
        }

        public IItem SourceItem
        {
            get => sourceItem;
            internal set
            {
                if (sourceItem?.Id == value?.Id)
                {
                    sourceItem = value;
                    return;
                }

                sourceItem = value;
                targetItem = null;
                resolvedTargetSourceId = null;
            }
        }

        public IItem TargetItem
        {
            get
            {
                if (SourceItem == null || targetRepository == null)
                    return null;

                if (resolvedTargetSourceId == SourceItem.Id)
                    return targetItem;

                var targetData = targetRepository.GetById(SourceItem.Id);
                targetItem = ResolvedItem.FromTargetData(targetRepository, this, targetData, GetTargetFieldsAsync);
                resolvedTargetSourceId = SourceItem.Id;
                return targetItem;
            }
        }

        public IItem RootItem { get; internal set; }
        public string RootPath { get; internal set; }
        public Guid? RootId { get; internal set; }
        public bool IncludeRoot { get; internal set; }
        public bool IncludeChildren { get; internal set; }
        public bool IncludeDescendants { get; internal set; }
        public bool EnableFieldCache { get; internal set; }
        public string Path => RootPath;

        internal Task<IItemFields> GetSourceFieldsAsync(CancellationToken cancellationToken = default)
        {
            if (SourceItem == null)
                return Task.FromResult<IItemFields>(ItemFieldSnapshot.Empty);

            return GetSourceFieldsAsync(SourceItem.Id, cancellationToken);
        }

        internal Task<IItemFields> GetSourceFieldsAsync(Guid itemId, CancellationToken cancellationToken = default)
        {
            return GetOrAddCachedFieldsAsync(
                sourceFieldCache,
                itemId,
                () => sourceRepository.GetFieldsAsync(itemId, this, cancellationToken),
                cancellationToken);
        }

        internal async Task<IItemFields> GetTargetFieldsAsync(IItem target, CancellationToken cancellationToken = default)
        {
            if (target == null)
                return null;

            return await GetTargetFieldsAsync(target.Id, cancellationToken).ConfigureAwait(false);
        }

        internal async Task<IItemFields> GetTargetFieldsAsync(Guid itemId, CancellationToken cancellationToken = default)
        {
            if (targetRepository == null)
                return null;

            return await GetOrAddCachedFieldsAsync(
                targetFieldCache,
                itemId,
                () => targetRepository.GetFieldsAsync(itemId, this, cancellationToken),
                cancellationToken).ConfigureAwait(false);
        }

        private async Task<IItemFields> GetOrAddCachedFieldsAsync(Dictionary<Guid, ItemFieldSnapshot> cache, Guid id, Func<Task<ItemFieldSnapshot>> loader, CancellationToken cancellationToken)
        {
            if (loader == null)
                throw new ArgumentNullException(nameof(loader));

            if (EnableFieldCache && cache.TryGetValue(id, out var cached))
                return cached;

            cancellationToken.ThrowIfCancellationRequested();
            var fields = await loader().ConfigureAwait(false) ?? ItemFieldSnapshot.Empty;
            if (EnableFieldCache)
                cache[id] = fields;
            return fields;
        }
    }
}
