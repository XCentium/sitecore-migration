using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.V3.Caching;
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.TestSupport;
using Xunit;

namespace Nevnet.Sitecore.Migration.Runtime.Tests.Hosting
{
    public sealed class RemoteProviderContractTests
    {
        [Fact]
        public async Task ProviderBoundsParallelRequestsAndExposesDiagnostics()
        {
            var provider = Provider(8, new FakeRemoteProviderOptions
            {
                MaxConcurrentRequests = 2,
                RequestLatency = TimeSpan.FromMilliseconds(20)
            });
            using var runtime = new MigrationRuntimeBuilder().AddProvider(provider).Build();
            await using var session = await runtime.OpenSessionAsync(Options());
            var repository = session.Repositories.Get("source");

            await Task.WhenAll(Enumerable.Range(1, 8)
                .Select(index => repository.GetFieldsAsync(Id(index)).AsTask()));

            var diagnostics = session.GetProviderDiagnostics()["source"];
            Assert.Equal(8, diagnostics.RequestCount);
            Assert.InRange(diagnostics.PeakConcurrentRequests, 1, 2);
            Assert.True(diagnostics.ThrottleCount > 0);
            Assert.Equal(0, diagnostics.ActiveRequests);
        }

        [Fact]
        public async Task ProviderRetriesOnlyItsIdempotentReadAndReportsTheRetry()
        {
            var provider = Provider(1, new FakeRemoteProviderOptions
            {
                TransientFailuresPerLocator = 1,
                MaxRetries = 1
            });
            using var runtime = new MigrationRuntimeBuilder().AddProvider(provider).Build();
            await using var session = await runtime.OpenSessionAsync(Options());

            var fields = await session.Repositories.Get("source").GetFieldsAsync(Id(1));

            Assert.Equal("Item 1", fields.GetValue("Title"));
            var diagnostics = session.GetProviderDiagnostics()["source"];
            Assert.Equal(2, diagnostics.RequestCount);
            Assert.Equal(1, diagnostics.RetryCount);
        }

        [Fact]
        public async Task ProviderDistinguishesTimeoutFromCallerCancellation()
        {
            var timeoutProvider = Provider(1, new FakeRemoteProviderOptions
            {
                RequestLatency = TimeSpan.FromMilliseconds(100),
                RequestTimeout = TimeSpan.FromMilliseconds(5)
            });
            using (var runtime = new MigrationRuntimeBuilder().AddProvider(timeoutProvider).Build())
            await using (var session = await runtime.OpenSessionAsync(Options()))
            {
                await Assert.ThrowsAsync<TimeoutException>(() =>
                    session.Repositories.Get("source").GetFieldsAsync(Id(1)).AsTask());
                Assert.Equal(1, session.GetProviderDiagnostics()["source"].TimeoutCount);
            }

            var cancellationProvider = Provider(1, new FakeRemoteProviderOptions
            {
                RequestLatency = TimeSpan.FromMilliseconds(100)
            });
            using (var runtime = new MigrationRuntimeBuilder().AddProvider(cancellationProvider).Build())
            await using (var session = await runtime.OpenSessionAsync(Options()))
            using (var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(5)))
            {
                await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                    session.Repositories.Get("source").GetFieldsAsync(Id(1), cancellationToken: cancellation.Token).AsTask());
                Assert.Equal(1, session.GetProviderDiagnostics()["source"].CancellationCount);
            }
        }

        [Fact]
        public async Task PersistedIndexAvoidsASecondUpstreamEnumeration()
        {
            var provider = Provider(2, new FakeRemoteProviderOptions());
            using var runtime = new MigrationRuntimeBuilder().AddProvider(provider).Build();
            var folder = Path.Combine(Path.GetTempPath(), "Nevnet.Sitecore.Migration.Remote.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var indexPath = Path.Combine(folder, "remote.index");
                var first = Options();
                first.Repositories[0].IndexOutputPath = indexPath;
                await using (var session = await runtime.OpenSessionAsync(first))
                    Assert.Equal(1, session.GetProviderDiagnostics()["source"].UpstreamEnumerationCount);

                var second = Options();
                second.Repositories[0].IndexPath = indexPath;
                await using (var session = await runtime.OpenSessionAsync(second))
                    Assert.Equal(1, session.GetProviderDiagnostics()["source"].UpstreamEnumerationCount);

                Assert.Equal(1, provider.UpstreamEnumerationCount);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static MigrationSessionOptions Options()
        {
            return new MigrationSessionOptions
            {
                FieldCache = FieldCacheOptions.Disabled,
                Repositories = new[] { RepositoryDefinition.Source("fake-remote", "remote") }
            };
        }

        private static FakeRemoteRepositoryProvider Provider(int count, FakeRemoteProviderOptions options)
        {
            var records = Enumerable.Range(1, count)
                .Select(index => new ProviderIndexRecord(
                    Id(index),
                    Guid.Empty,
                    new Guid("22222222-2222-2222-2222-222222222222"),
                    "Item " + index,
                    "/sitecore/content/Item " + index,
                    new ProviderItemLocator("remote-id", index.ToString())))
                .ToArray();
            var fields = records.ToDictionary(
                record => record.Locator.Value,
                record => (IItemFields)ItemFieldSnapshot.FromContainer(
                    new FieldContainer().SetShared("Title", record.Name)),
                StringComparer.Ordinal);
            return new FakeRemoteRepositoryProvider(records, fields, options);
        }

        private static Guid Id(int value)
            => Guid.Parse($"00000000-0000-0000-0000-{value:D12}");
    }
}
