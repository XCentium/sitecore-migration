using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Runtime.V3.Hosting
{
    internal sealed class FaultLatchingOpenRepositorySource : IOpenRepositorySource, IProviderDiagnostics
    {
        private readonly IOpenRepositorySource inner;
        private readonly Action<Exception> latch;

        public FaultLatchingOpenRepositorySource(IOpenRepositorySource inner, Action<Exception> latch)
        {
            this.inner = inner ?? throw new ArgumentNullException(nameof(inner));
            this.latch = latch ?? throw new ArgumentNullException(nameof(latch));
        }

        public RepositoryIdentity Identity => inner.Identity;
        public RepositoryCapabilities Capabilities => inner.Capabilities;
        public IReadOnlyList<ProviderIndexRecord> IndexRecords => inner.IndexRecords;

        public ProviderDiagnosticsSnapshot GetProviderDiagnostics()
            => inner is IProviderDiagnostics diagnostics
                ? diagnostics.GetProviderDiagnostics()
                : ProviderDiagnosticsSnapshot.Empty;

        public async ValueTask<IItemFields> LoadFieldsAsync(ProviderItemLocator locator, CancellationToken cancellationToken = default)
        {
            try
            {
                var fields = await inner.LoadFieldsAsync(locator, cancellationToken).ConfigureAwait(false);
                if (fields == null)
                    throw new RepositoryFormatException(
                        $"Provider '{inner.Identity?.ProviderName}' returned null fields for locator '{locator}'.");
                return fields;
            }
            catch (RepositoryFormatException exception)
            {
                latch(exception);
                throw;
            }
        }

        public async ValueTask<string> LoadBlobValueAsync(ProviderItemLocator locator, string language = null, int? version = null, CancellationToken cancellationToken = default)
        {
            try
            {
                return await inner.LoadBlobValueAsync(locator, language, version, cancellationToken).ConfigureAwait(false);
            }
            catch (RepositoryFormatException exception)
            {
                latch(exception);
                throw;
            }
        }

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }
}
