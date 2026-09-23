using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.V3.Caching;
using Nevnet.Sitecore.Migration.Runtime.V3.Instructions;
using Nevnet.Sitecore.Migration.Runtime.V3.Repository;
using Nevnet.Sitecore.Migration.Sdk;

namespace Nevnet.Sitecore.Migration.Runtime
{
    public sealed class MigrationSession : IAsyncDisposable
    {
        private readonly IReadOnlyDictionary<string, IItemRepository> repositories;
        private readonly IReadOnlyList<IAsyncDisposable> ownedRepositories;
        private readonly IReadOnlyDictionary<string, RepositoryFieldCache> fieldCaches;
        private Exception fatalFault;
        private int disposed;

        internal MigrationSession(
            IReadOnlyDictionary<string, IItemRepository> repositories,
            IReadOnlyList<IAsyncDisposable> ownedRepositories,
            IReadOnlyDictionary<string, RepositoryFieldCache> fieldCaches,
            IReadOnlyDictionary<string, FieldCacheStatistics> cacheStatistics)
        {
            this.repositories = repositories ?? throw new ArgumentNullException(nameof(repositories));
            this.ownedRepositories = ownedRepositories ?? throw new ArgumentNullException(nameof(ownedRepositories));
            this.fieldCaches = fieldCaches ?? throw new ArgumentNullException(nameof(fieldCaches));
            Repositories = new V3.Hosting.RuntimeRepositoryCollection(repositories);
            FieldCacheStatistics = cacheStatistics ?? throw new ArgumentNullException(nameof(cacheStatistics));
        }

        public IRepositoryCollection Repositories { get; }
        public IReadOnlyDictionary<string, FieldCacheStatistics> FieldCacheStatistics { get; }

        public IReadOnlyDictionary<string, ProviderDiagnosticsSnapshot> GetProviderDiagnostics()
        {
            ThrowIfUnavailable();
            var snapshots = new Dictionary<string, ProviderDiagnosticsSnapshot>(StringComparer.OrdinalIgnoreCase);
            foreach (var repository in repositories)
                snapshots[repository.Key] = repository.Value is IProviderDiagnostics diagnostics
                    ? diagnostics.GetProviderDiagnostics()
                    : ProviderDiagnosticsSnapshot.Empty;
            return snapshots;
        }

        public void ClearFieldCache(string repositoryAlias)
        {
            ThrowIfUnavailable();
            ResolveCache(repositoryAlias).Clear();
        }

        public void ClearFieldCache(string repositoryAlias, Guid itemId)
        {
            ThrowIfUnavailable();
            ResolveCache(repositoryAlias).Clear(itemId);
        }

        public MigrationJob CreateJob(string migrationName, string outputFolder)
        {
            ThrowIfUnavailable();
            return CreateJobCore(migrationName, outputFolder, ownsSession: false);
        }

        public MigrationJob CreateJob(InstructionOutputEntry output, bool disposeOutputWithJob)
        {
            ThrowIfUnavailable();
            if (output == null)
                throw new ArgumentNullException(nameof(output));
            return new MigrationJob(
                repositories,
                output,
                FieldCacheStatistics,
                GetFatalFault,
                ownedSession: null,
                ownsOutput: disposeOutputWithJob);
        }

        public async Task<InstructionPublicationReport> RunAsync(
            string migrationName,
            string outputFolder,
            Func<IMigrationJob, CancellationToken, Task> migration,
            CancellationToken cancellationToken = default)
        {
            if (migration == null)
                throw new ArgumentNullException(nameof(migration));

            ThrowIfUnavailable();
            MigrationJob job;
            try
            {
                job = CreateJobCore(migrationName, outputFolder, ownsSession: false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                throw new InstructionPublicationException(
                    $"Instruction output could not be created for migration '{migrationName}'.",
                    exception,
                    Array.Empty<InstructionFilePublication>(),
                    null);
            }

            await using (job)
            try
            {
                await migration(job, cancellationToken).ConfigureAwait(false);
                return await job.CompleteAsync(cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                await job.AbortAsync().ConfigureAwait(false);
                throw;
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
                return;

            for (var index = ownedRepositories.Count - 1; index >= 0; index--)
                await ownedRepositories[index].DisposeAsync().ConfigureAwait(false);
        }

        internal MigrationJob CreateOwnedJob(string migrationName, string outputFolder)
        {
            ThrowIfUnavailable();
            return CreateJobCore(migrationName, outputFolder, ownsSession: true);
        }

        internal void LatchFatalFault(Exception exception)
        {
            if (exception != null)
                Interlocked.CompareExchange(ref fatalFault, exception, null);
        }

        internal Exception GetFatalFault() => Volatile.Read(ref fatalFault);

        private MigrationJob CreateJobCore(string migrationName, string outputFolder, bool ownsSession)
        {
            if (string.IsNullOrWhiteSpace(migrationName))
                throw new ArgumentException("A migration name is required.", nameof(migrationName));
            if (string.IsNullOrWhiteSpace(outputFolder))
                throw new ArgumentException("An output folder is required.", nameof(outputFolder));

            var output = new InstructionOutputEntry(System.IO.Path.GetFullPath(outputFolder), migrationName);
            return new MigrationJob(
                repositories,
                output,
                FieldCacheStatistics,
                GetFatalFault,
                ownsSession ? this : null,
                ownsOutput: true);
        }

        private void ThrowIfUnavailable()
        {
            if (Volatile.Read(ref disposed) != 0)
                throw new ObjectDisposedException(nameof(MigrationSession));

            var fault = GetFatalFault();
            if (fault != null)
                ExceptionDispatchInfo.Capture(fault).Throw();
        }

        private RepositoryFieldCache ResolveCache(string repositoryAlias)
        {
            if (string.IsNullOrWhiteSpace(repositoryAlias))
                throw new ArgumentException("A repository alias is required.", nameof(repositoryAlias));
            if (!fieldCaches.TryGetValue(repositoryAlias, out var cache))
                throw new KeyNotFoundException($"Repository '{repositoryAlias}' is not part of this migration session.");
            return cache;
        }
    }
}
