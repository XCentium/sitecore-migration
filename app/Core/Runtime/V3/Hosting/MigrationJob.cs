using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.V3.Caching;
using Nevnet.Sitecore.Migration.Runtime.V3.Instructions;
using Nevnet.Sitecore.Migration.Sdk;

namespace Nevnet.Sitecore.Migration.Runtime
{
    public sealed class MigrationJob : IMigrationJob, IAsyncDisposable
    {
        private readonly InstructionOutputEntry output;
        private readonly Func<Exception> fatalFaultAccessor;
        private readonly IAsyncDisposable ownedSession;
        private readonly bool ownsOutput;
        private int completed;

        internal MigrationJob(
            IReadOnlyDictionary<string, IItemRepository> repositories,
            InstructionOutputEntry output,
            IReadOnlyDictionary<string, FieldCacheStatistics> cacheStatistics,
            Func<Exception> fatalFaultAccessor,
            IAsyncDisposable ownedSession = null,
            bool ownsOutput = true)
        {
            Repositories = new V3.Hosting.RuntimeRepositoryCollection(repositories);
            this.output = output;
            this.fatalFaultAccessor = fatalFaultAccessor ?? throw new ArgumentNullException(nameof(fatalFaultAccessor));
            this.ownedSession = ownedSession;
            this.ownsOutput = ownsOutput;
            Instructions = output.Instructions;
            FieldCacheStatistics = cacheStatistics;
        }

        public IRepositoryCollection Repositories { get; }
        public IInstructionSink Instructions { get; }
        public IReadOnlyDictionary<string, FieldCacheStatistics> FieldCacheStatistics { get; }

        public IOwnedInstructionSink CreateInstructionFile(string name) => output.CreateInstructionFile(name);

        public async Task<InstructionPublicationReport> CompleteAsync(CancellationToken cancellationToken = default)
        {
            var fatalFault = fatalFaultAccessor();
            if (fatalFault != null)
            {
                await output.AbortAsync().ConfigureAwait(false);
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(fatalFault).Throw();
            }

            var report = await output.SealAndPublishAsync(cancellationToken).ConfigureAwait(false);
            Interlocked.Exchange(ref completed, 1);
            return report;
        }

        public Task AbortAsync() => output.AbortAsync();

        public async ValueTask DisposeAsync()
        {
            if (ownsOutput && Volatile.Read(ref completed) == 0)
                await output.AbortAsync().ConfigureAwait(false);

            if (ownsOutput)
                await output.DisposeAsync().ConfigureAwait(false);
            if (ownedSession != null)
                await ownedSession.DisposeAsync().ConfigureAwait(false);
        }
    }
}
