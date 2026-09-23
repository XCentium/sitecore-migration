using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.V3.Caching;
using Nevnet.Sitecore.Migration.Runtime.V3.Hosting;
using Nevnet.Sitecore.Migration.Runtime.V3.Indexing;
using Nevnet.Sitecore.Migration.Runtime.V3.Instructions;
using Nevnet.Sitecore.Migration.Runtime.V3.Repository;
using Nevnet.Sitecore.Migration.Sdk;

namespace Nevnet.Sitecore.Migration.Runtime
{
    public sealed class MigrationRuntime : IDisposable
    {
        private readonly IReadOnlyDictionary<string, IRepositoryProvider> providers;
        private readonly RepositoryIndexStore indexStore = new RepositoryIndexStore();
        private int disposed;

        internal MigrationRuntime(IReadOnlyDictionary<string, IRepositoryProvider> providers)
        {
            this.providers = providers ?? throw new ArgumentNullException(nameof(providers));
        }

        public async Task<MigrationJob> CreateJobAsync(
            MigrationJobOptions options,
            CancellationToken cancellationToken = default)
        {
            ValidateJobOptions(options);
            var session = await OpenSessionAsync(options.ToSessionOptions(), cancellationToken).ConfigureAwait(false);
            try
            {
                return session.CreateOwnedJob(options.MigrationName, options.OutputFolder);
            }
            catch
            {
                await session.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        public async Task<MigrationSession> OpenSessionAsync(
            MigrationSessionOptions options,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ValidateSessionOptions(options);

            var repositories = new Dictionary<string, IItemRepository>(StringComparer.OrdinalIgnoreCase);
            var ownedRepositories = new List<IAsyncDisposable>();
            var statistics = new Dictionary<string, FieldCacheStatistics>(StringComparer.OrdinalIgnoreCase);
            var fieldCaches = new Dictionary<string, RepositoryFieldCache>(StringComparer.OrdinalIgnoreCase);
            var sharedBudget = CreateSharedBudget(options.FieldCache);
            MigrationSession session = null;

            try
            {
                foreach (var registration in options.ExistingRepositories ?? Array.Empty<RepositoryRegistration>())
                {
                    if (registration?.Repository == null)
                        throw new ArgumentException("Existing repository registrations require a repository.", nameof(options));
                    var repository = registration.Repository;
                    if (repositories.ContainsKey(repository.Alias))
                        throw new InvalidOperationException($"Repository alias '{repository.Alias}' is configured more than once.");
                    repositories.Add(repository.Alias, repository);
                    if (registration.DisposeWithSession)
                    {
                        if (!(repository is IAsyncDisposable disposable))
                            throw new ArgumentException(
                                $"Repository '{repository.Alias}' cannot be owned because it is not asynchronously disposable.",
                                nameof(options));
                        ownedRepositories.Add(disposable);
                    }
                }

                foreach (var definition in options.Repositories)
                {
                    ValidateDefinition(definition);
                    if (repositories.ContainsKey(definition.Alias))
                        throw new InvalidOperationException($"Repository alias '{definition.Alias}' is configured more than once.");
                    if (!providers.TryGetValue(definition.ProviderName, out var provider))
                        throw new NotSupportedException($"Repository provider '{definition.ProviderName}' is not registered.");

                    RepositoryIndexSnapshot persisted = null;
                    if (!string.IsNullOrWhiteSpace(definition.IndexPath))
                    {
                        persisted = await indexStore.LoadAsync(definition.IndexPath, cancellationToken).ConfigureAwait(false);
                        if (!string.Equals(persisted.RepositoryAlias, definition.Alias, StringComparison.OrdinalIgnoreCase))
                            throw new RepositoryFormatException(
                                $"Persisted index alias '{persisted.RepositoryAlias}' does not match configured alias '{definition.Alias}'.");
                    }

                    var opened = await provider.OpenAsync(new RepositoryOpenRequest
                    {
                        Alias = definition.Alias,
                        Source = definition.SourcePath,
                        PersistedIndex = persisted,
                        ProviderOptions = definition.ProviderOptions
                    }, cancellationToken).ConfigureAwait(false);

                    FaultLatchingOpenRepositorySource faultingSource;
                    RepositoryFieldCache cache;
                    RuntimeItemRepository repository;
                    try
                    {
                        faultingSource = new FaultLatchingOpenRepositorySource(opened, exception => session?.LatchFatalFault(exception));
                        var cacheOptions = ResolveCacheOptions(options, definition.Alias);
                        cache = new RepositoryFieldCache(faultingSource, cacheOptions, cancellationToken, sharedBudget);
                        repository = new RuntimeItemRepository(definition.Alias, faultingSource, cache, ownsSource: true);
                    }
                    catch
                    {
                        await opened.DisposeAsync().ConfigureAwait(false);
                        throw;
                    }

                    repositories.Add(definition.Alias, repository);
                    ownedRepositories.Add(repository);
                    statistics.Add(definition.Alias, cache.Statistics);
                    fieldCaches.Add(definition.Alias, cache);

                    if (!string.IsNullOrWhiteSpace(definition.IndexOutputPath))
                    {
                        await indexStore.SaveAsync(
                            definition.IndexOutputPath,
                            CreateSnapshot(definition.Alias, faultingSource),
                            cancellationToken).ConfigureAwait(false);
                    }
                }

                session = new MigrationSession(repositories, ownedRepositories, fieldCaches, statistics);
                return session;
            }
            catch
            {
                for (var index = ownedRepositories.Count - 1; index >= 0; index--)
                    await ownedRepositories[index].DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        public async Task<InstructionPublicationReport> RunAsync(
            MigrationJobOptions options,
            Func<IMigrationJob, CancellationToken, Task> migration,
            CancellationToken cancellationToken = default)
        {
            if (migration == null)
                throw new ArgumentNullException(nameof(migration));

            ValidateJobOptions(options);
            await using var session = await OpenSessionAsync(options.ToSessionOptions(), cancellationToken).ConfigureAwait(false);
            return await session.RunAsync(
                options.MigrationName,
                options.OutputFolder,
                migration,
                cancellationToken).ConfigureAwait(false);
        }

        public void Dispose()
        {
            Interlocked.Exchange(ref disposed, 1);
        }

        private static RepositoryIndexSnapshot CreateSnapshot(string alias, IOpenRepositorySource source)
        {
            return new RepositoryIndexSnapshot
            {
                SchemaVersion = 1,
                ProviderName = source.Identity.ProviderName,
                ProviderFormatVersion = source.Identity.ProviderFormatVersion,
                CorpusIdentity = source.Identity.CorpusIdentity,
                RepositoryAlias = alias,
                CreatedUtc = DateTime.UtcNow,
                Provenance = "runtime-build",
                ValidationMode = "provider",
                Records = source.IndexRecords
            };
        }

        private static FieldCacheOptions ResolveCacheOptions(MigrationSessionOptions options, string alias)
        {
            if (options.RepositoryFieldCaches != null && options.RepositoryFieldCaches.TryGetValue(alias, out var repositoryOptions))
                return repositoryOptions;

            var global = options.FieldCache ?? FieldCacheOptions.Default;
            return new FieldCacheOptions
            {
                Enabled = global.Enabled,
                EvictionPolicy = global.EvictionPolicy
            };
        }

        private static FieldCacheBudget CreateSharedBudget(FieldCacheOptions options)
        {
            options = options ?? FieldCacheOptions.Default;
            options.CloneAndValidate();
            return options.Enabled && options.MemoryLimitBytes.HasValue
                ? new FieldCacheBudget(options.MemoryLimitBytes)
                : null;
        }

        private static void ValidateJobOptions(MigrationJobOptions options)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));
            if (string.IsNullOrWhiteSpace(options.MigrationName))
                throw new ArgumentException("A migration name is required.", nameof(options));
            if (string.IsNullOrWhiteSpace(options.OutputFolder))
                throw new ArgumentException("An output folder is required.", nameof(options));
            ValidateSessionOptions(options.ToSessionOptions());
        }

        private static void ValidateSessionOptions(MigrationSessionOptions options)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));
            if (options.Repositories == null)
                throw new ArgumentException("The repository collection cannot be null.", nameof(options));
            if (options.ExistingRepositories == null)
                throw new ArgumentException("The existing repository collection cannot be null.", nameof(options));
        }

        private static void ValidateDefinition(RepositoryDefinition definition)
        {
            if (definition == null)
                throw new ArgumentException("Repository definitions cannot contain null values.", nameof(definition));
            if (string.IsNullOrWhiteSpace(definition.Alias))
                throw new ArgumentException("A repository alias is required.", nameof(definition));
            if (string.IsNullOrWhiteSpace(definition.ProviderName))
                throw new ArgumentException($"Repository '{definition.Alias}' requires a provider name.", nameof(definition));
            if (string.IsNullOrWhiteSpace(definition.SourcePath))
                throw new ArgumentException($"Repository '{definition.Alias}' requires a source.", nameof(definition));
        }

        private void ThrowIfDisposed()
        {
            if (Volatile.Read(ref disposed) != 0)
                throw new ObjectDisposedException(nameof(MigrationRuntime));
        }
    }
}
