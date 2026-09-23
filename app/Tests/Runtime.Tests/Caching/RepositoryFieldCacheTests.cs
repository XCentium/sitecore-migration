using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.V3.Caching;
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Runtime.Tests.Caching
{
    public sealed class RepositoryFieldCacheTests
    {
        [Fact]
        public async Task ConcurrentDefaultReadsShareOneProviderLoad()
        {
            var source = new FakeSource(async call =>
            {
                await Task.Delay(30);
                return Fields("Value " + call);
            });
            var cache = new RepositoryFieldCache(source);
            var locator = new ProviderItemLocator("memory", "1");
            var id = Guid.NewGuid();

            var first = cache.ReadAsync(id, locator, null, default).AsTask();
            var second = cache.ReadAsync(id, locator, null, default).AsTask();
            await Task.WhenAll(first, second);

            Assert.Equal(1, source.LoadCount);
            Assert.Same(first.Result, second.Result);
            Assert.Equal(1, cache.Statistics.SharedLoads);
        }

        [Fact]
        public async Task BypassDoesNotReadOrPopulateCache()
        {
            var source = new FakeSource(call => Task.FromResult<IItemFields>(Fields("Value " + call)));
            var cache = new RepositoryFieldCache(source);
            var locator = new ProviderItemLocator("memory", "1");
            var id = Guid.NewGuid();

            await cache.ReadAsync(id, locator, FieldReadOptions.BypassCache, default);
            await cache.ReadAsync(id, locator, FieldReadOptions.BypassCache, default);
            await cache.ReadAsync(id, locator, null, default);

            Assert.Equal(3, source.LoadCount);
            Assert.Equal(0, cache.Statistics.Hits);
        }

        [Fact]
        public async Task SuccessfulRefreshReplacesCachedValue()
        {
            var source = new FakeSource(call => Task.FromResult<IItemFields>(Fields("Value " + call)));
            var cache = new RepositoryFieldCache(source);
            var locator = new ProviderItemLocator("memory", "1");
            var id = Guid.NewGuid();

            var original = await cache.ReadAsync(id, locator, null, default);
            var refreshed = await cache.ReadAsync(id, locator, FieldReadOptions.RefreshCache, default);
            var cached = await cache.ReadAsync(id, locator, null, default);

            Assert.Equal("Value 1", original.GetShared("Title"));
            Assert.Equal("Value 2", refreshed.GetShared("Title"));
            Assert.Same(refreshed, cached);
        }

        [Fact]
        public async Task ValueLargerThanLimitIsReturnedButNotRetained()
        {
            var source = new FakeSource(call => Task.FromResult<IItemFields>(Fields(new string('x', 1000))));
            var cache = new RepositoryFieldCache(source, new FieldCacheOptions { MemoryLimitBytes = 32 });
            var locator = new ProviderItemLocator("memory", "1");
            var id = Guid.NewGuid();

            await cache.ReadAsync(id, locator, null, default);
            await cache.ReadAsync(id, locator, null, default);

            Assert.Equal(2, source.LoadCount);
            Assert.Equal(2, cache.Statistics.OversizedValues);
            Assert.Equal(0, cache.Statistics.RetainedBytes);
        }

        [Fact]
        public async Task LeastRecentlyUsedEntryIsEvictedAtTheConfiguredLimit()
        {
            var source = new FakeSource(call => Task.FromResult<IItemFields>(Fields("Value " + call)));
            var cache = new RepositoryFieldCache(source, new FieldCacheOptions { MemoryLimitBytes = 350 });
            var locator = new ProviderItemLocator("memory", "1");
            var firstId = Guid.NewGuid();
            var secondId = Guid.NewGuid();

            await cache.ReadAsync(firstId, locator, null, default);
            await cache.ReadAsync(secondId, locator, null, default);
            await cache.ReadAsync(secondId, locator, null, default);
            await cache.ReadAsync(firstId, locator, null, default);

            Assert.Equal(3, source.LoadCount);
            Assert.True(cache.Statistics.Evictions >= 1);
            Assert.Equal(1, cache.Statistics.Hits);
        }

        [Fact]
        public async Task ClearingAnItemDoesNotLetAnOlderInflightLoadRepopulateOrGetJoined()
        {
            var firstCompletion = new TaskCompletionSource<IItemFields>(TaskCreationOptions.RunContinuationsAsynchronously);
            var source = new FakeSource(call => call == 1
                ? firstCompletion.Task
                : Task.FromResult<IItemFields>(Fields("Value " + call)));
            var cache = new RepositoryFieldCache(source);
            var locator = new ProviderItemLocator("memory", "1");
            var id = Guid.NewGuid();

            var first = cache.ReadAsync(id, locator, null, default).AsTask();
            cache.Clear(id);
            var second = await cache.ReadAsync(id, locator, null, default);
            firstCompletion.SetResult(Fields("Value 1"));
            await first;
            var cached = await cache.ReadAsync(id, locator, null, default);

            Assert.Equal(2, source.LoadCount);
            Assert.Equal("Value 2", second.GetShared("Title"));
            Assert.Same(second, cached);
        }

        [Fact]
        public async Task DirectReadModesRejectNullProviderSnapshots()
        {
            var source = new FakeSource(call => Task.FromResult<IItemFields>(null));
            var cache = new RepositoryFieldCache(source, FieldCacheOptions.Disabled);

            await Assert.ThrowsAsync<InvalidOperationException>(() => cache.ReadAsync(
                Guid.NewGuid(),
                new ProviderItemLocator("memory", "1"),
                null,
                default).AsTask());
        }

        private static IItemFields Fields(string value)
        {
            return ItemFieldSnapshot.FromContainer(new FieldContainer().SetShared("Title", value));
        }

        private sealed class FakeSource : IOpenRepositorySource
        {
            private readonly Func<int, Task<IItemFields>> load;
            private int loadCount;

            public FakeSource(Func<int, Task<IItemFields>> load)
            {
                this.load = load;
            }

            public int LoadCount => Volatile.Read(ref loadCount);
            public RepositoryIdentity Identity { get; } = new RepositoryIdentity("fake", "test", "1");
            public RepositoryCapabilities Capabilities { get; } = new RepositoryCapabilities();
            public IReadOnlyList<ProviderIndexRecord> IndexRecords { get; } = Array.Empty<ProviderIndexRecord>();

            public ValueTask<IItemFields> LoadFieldsAsync(ProviderItemLocator locator, CancellationToken cancellationToken = default)
            {
                var call = Interlocked.Increment(ref loadCount);
                return new ValueTask<IItemFields>(load(call));
            }

            public ValueTask<string> LoadBlobValueAsync(ProviderItemLocator locator, string language = null, int? version = null, CancellationToken cancellationToken = default)
            {
                return new ValueTask<string>((string)null);
            }

            public ValueTask DisposeAsync() => default;
        }
    }
}
