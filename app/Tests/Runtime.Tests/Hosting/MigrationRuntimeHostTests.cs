using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.V3.Indexing;
using Nevnet.Sitecore.Migration.Runtime.V3.Repository;
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Runtime.Tests.Hosting
{
    public sealed class MigrationRuntimeHostTests
    {
        [Fact]
        public async Task RunAsyncOpensNamedRepositoryAndPublishesDefaultOutput()
        {
            var provider = new FakeProvider();
            using var runtime = new MigrationRuntimeBuilder().AddProvider(provider).Build();
            var output = NewDirectory();

            try
            {
                var report = await runtime.RunAsync(
                    Options(output),
                    async (job, cancellationToken) =>
                    {
                        var source = job.Repositories.Get("source");
                        var query = ItemQuery.Create()
                            .Path("/sitecore/content/Home")
                                .RootOnly()
                            .Build();
                        var results = source.ExecuteQuery(query);

                        foreach (var current in results)
                        {
                            var fields = await current.GetFieldsAsync(cancellationToken: cancellationToken);
                            job.Instructions.CreateItemWithFields(
                                current.Item,
                                fields.ToFieldContainer(),
                                parentId: "{33333333-3333-3333-3333-333333333333}");
                        }
                    });

                Assert.Equal(2, report.InstructionCount);
                Assert.True(File.Exists(Path.Combine(output, "test.migration.ndjson")));
                Assert.Equal(1, provider.OpenCount);
                Assert.Equal(1, provider.Source.FieldLoadCount);
            }
            finally
            {
                Directory.Delete(output, true);
            }
        }

        [Fact]
        public async Task CaughtProviderFailureStillPreventsPublication()
        {
            var provider = new FakeProvider { ThrowOnFields = true };
            using var runtime = new MigrationRuntimeBuilder().AddProvider(provider).Build();
            var output = NewDirectory();

            try
            {
                await Assert.ThrowsAsync<RepositoryFormatException>(() => runtime.RunAsync(
                    Options(output),
                    async (job, cancellationToken) =>
                    {
                        var source = job.Repositories.Get("source");
                        var item = source.FindByPath("/sitecore/content/Home");
                        try
                        {
                            await source.GetFieldsAsync(item.Id, cancellationToken: cancellationToken);
                        }
                        catch (RepositoryFormatException)
                        {
                        }

                        job.Instructions.DeleteItem(item);
                    }));

                Assert.False(File.Exists(Path.Combine(output, "test.migration.ndjson")));
            }
            finally
            {
                Directory.Delete(output, true);
            }
        }

        [Fact]
        public async Task PersistedIndexIsPassedBackWithoutChangingRecords()
        {
            var provider = new FakeProvider();
            using var runtime = new MigrationRuntimeBuilder().AddProvider(provider).Build();
            var output = NewDirectory();
            var indexPath = Path.Combine(output, "source.pb");

            try
            {
                var firstOptions = Options(output);
                firstOptions.Repositories[0].IndexOutputPath = indexPath;
                await runtime.RunAsync(firstOptions, (job, token) => Task.CompletedTask);

                var secondOptions = Options(output);
                secondOptions.MigrationName = "second";
                secondOptions.Repositories[0].IndexPath = indexPath;
                await runtime.RunAsync(secondOptions, (job, token) => Task.CompletedTask);

                Assert.NotNull(provider.LastRequest.PersistedIndex);
                Assert.Single(provider.LastRequest.PersistedIndex.Records);
            }
            finally
            {
                Directory.Delete(output, true);
            }
        }

        [Fact]
        public async Task RepositorySpecificProviderOptionsArePassedToEachOpen()
        {
            var provider = new FakeProvider();
            using var runtime = new MigrationRuntimeBuilder().AddProvider(provider).Build();
            var output = NewDirectory();

            try
            {
                var options = Options(output);
                options.Repositories[0].ProviderOptions = new Dictionary<string, string>
                {
                    ["endpoint"] = "authoring"
                };

                await runtime.RunAsync(options, (job, token) => Task.CompletedTask);

                Assert.Equal("authoring", provider.LastRequest.ProviderOptions["endpoint"]);
            }
            finally
            {
                Directory.Delete(output, true);
            }
        }

        [Fact]
        public async Task SessionOpensRepositoriesOnceAndReusesFieldCacheAcrossEntries()
        {
            var provider = new FakeProvider();
            using var runtime = new MigrationRuntimeBuilder().AddProvider(provider).Build();
            var output = NewDirectory();

            try
            {
                await using var session = await runtime.OpenSessionAsync(new MigrationSessionOptions
                {
                    Repositories = new[] { RepositoryDefinition.Source("fake", "memory") }
                });

                Func<IMigrationJob, CancellationToken, Task> readAndWrite = async (job, cancellationToken) =>
                {
                    var source = job.Repositories.Get("source");
                    var item = source.FindByPath("/sitecore/content/Home");
                    await source.GetFieldsAsync(item.Id, cancellationToken: cancellationToken);
                    job.Instructions.DeleteItem(item);
                };

                await session.RunAsync("first", output, readAndWrite);
                await session.RunAsync("second", output, readAndWrite);

                Assert.Equal(1, provider.OpenCount);
                Assert.Equal(1, provider.Source.FieldLoadCount);
                Assert.True(File.Exists(Path.Combine(output, "first.ndjson")));
                Assert.True(File.Exists(Path.Combine(output, "second.ndjson")));
            }
            finally
            {
                Directory.Delete(output, true);
            }
        }

        [Fact]
        public async Task FatalProviderFaultPoisonsRemainingSessionEntries()
        {
            var provider = new FakeProvider { ThrowOnFields = true };
            using var runtime = new MigrationRuntimeBuilder().AddProvider(provider).Build();
            var output = NewDirectory();

            try
            {
                await using var session = await runtime.OpenSessionAsync(new MigrationSessionOptions
                {
                    Repositories = new[] { RepositoryDefinition.Source("fake", "memory") }
                });

                await Assert.ThrowsAsync<RepositoryFormatException>(() => session.RunAsync(
                    "first",
                    output,
                    async (job, cancellationToken) =>
                    {
                        var source = job.Repositories.Get("source");
                        var item = source.FindByPath("/sitecore/content/Home");
                        try
                        {
                            await source.GetFieldsAsync(item.Id, cancellationToken: cancellationToken);
                        }
                        catch (RepositoryFormatException)
                        {
                        }
                    }));

                await Assert.ThrowsAsync<RepositoryFormatException>(() => session.RunAsync(
                    "second",
                    output,
                    (job, cancellationToken) => Task.CompletedTask));

                Assert.False(File.Exists(Path.Combine(output, "first.ndjson")));
                Assert.False(File.Exists(Path.Combine(output, "second.ndjson")));
            }
            finally
            {
                Directory.Delete(output, true);
            }
        }

        [Fact]
        public async Task GlobalFieldCacheLimitIsSharedAcrossRepositories()
        {
            var provider = new FakeProvider();
            using var runtime = new MigrationRuntimeBuilder().AddProvider(provider).Build();
            var output = NewDirectory();

            try
            {
                await using var session = await runtime.OpenSessionAsync(new MigrationSessionOptions
                {
                    FieldCache = new Nevnet.Sitecore.Migration.Runtime.V3.Caching.FieldCacheOptions
                    {
                        MemoryLimitBytes = 350
                    },
                    Repositories = new[]
                    {
                        RepositoryDefinition.Source("fake", "source-memory"),
                        RepositoryDefinition.Target("fake", "target-memory")
                    }
                });

                await session.RunAsync("bounded", output, async (job, cancellationToken) =>
                {
                    foreach (var repository in job.Repositories)
                    {
                        var item = repository.FindByPath("/sitecore/content/Home");
                        await repository.GetFieldsAsync(item.Id, cancellationToken: cancellationToken);
                    }
                });

                long retained = 0;
                long evictions = 0;
                foreach (var statistics in session.FieldCacheStatistics.Values)
                {
                    retained += statistics.RetainedBytes;
                    evictions += statistics.Evictions;
                }

                Assert.True(retained <= 350);
                Assert.True(evictions >= 1);
            }
            finally
            {
                Directory.Delete(output, true);
            }
        }

        [Fact]
        public async Task EmbeddedHostCanBorrowAnExistingRepositoryWithExplicitOwnership()
        {
            var source = new FakeSource(false, null);
            await using var repository = new RuntimeItemRepository("external", source);
            using var runtime = new MigrationRuntimeBuilder().Build();
            var output = NewDirectory();

            try
            {
                await using (var session = await runtime.OpenSessionAsync(new MigrationSessionOptions
                {
                    ExistingRepositories = new[] { RepositoryRegistration.Borrow(repository) }
                }))
                {
                    await session.RunAsync("external", output, (job, cancellationToken) =>
                    {
                        job.Instructions.DeleteItem(job.Repositories.Get("external").FindByPath("/sitecore/content/Home"));
                        return Task.CompletedTask;
                    });
                }

                Assert.NotNull(repository.FindByPath("/sitecore/content/Home"));
                Assert.True(File.Exists(Path.Combine(output, "external.ndjson")));
            }
            finally
            {
                Directory.Delete(output, true);
            }
        }

        [Fact]
        public async Task ProviderSourceIsDisposedWhenRepositoryConstructionFails()
        {
            var provider = new FakeProvider { DuplicateRecords = true };
            using var runtime = new MigrationRuntimeBuilder().AddProvider(provider).Build();

            await Assert.ThrowsAsync<RepositoryFormatException>(() => runtime.OpenSessionAsync(
                new MigrationSessionOptions
                {
                    Repositories = new[] { RepositoryDefinition.Source("fake", "memory") }
                }));

            Assert.Equal(1, provider.Source.DisposeCount);
        }

        [Fact]
        public async Task CaughtTransientProviderFailureDoesNotPoisonSessionPublication()
        {
            var provider = new FakeProvider { ThrowTransientOnFields = true };
            using var runtime = new MigrationRuntimeBuilder().AddProvider(provider).Build();
            var output = NewDirectory();

            try
            {
                var report = await runtime.RunAsync(Options(output), async (job, cancellationToken) =>
                {
                    var source = job.Repositories.Get("source");
                    var item = source.FindByPath("/sitecore/content/Home");
                    try
                    {
                        await source.GetFieldsAsync(item.Id, cancellationToken: cancellationToken);
                    }
                    catch (InvalidOperationException)
                    {
                    }
                    job.Instructions.DeleteItem(item);
                });

                Assert.Equal(1, report.InstructionCount);
                Assert.True(File.Exists(Path.Combine(output, "test.migration.ndjson")));
            }
            finally
            {
                Directory.Delete(output, true);
            }
        }

        private static MigrationJobOptions Options(string output)
        {
            return new MigrationJobOptions
            {
                MigrationName = "test.migration",
                OutputFolder = output,
                Repositories = new[] { RepositoryDefinition.Source("fake", "memory") }
            };
        }

        private static string NewDirectory()
        {
            var path = Path.Combine(Path.GetTempPath(), "Nevnet.Sitecore.Migration.Runtime.Tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }

        private sealed class FakeProvider : Nevnet.Sitecore.Migration.Sdk.IRepositoryProvider
        {
            public string Name => "fake";
            public int OpenCount { get; private set; }
            public bool ThrowOnFields { get; set; }
            public bool DuplicateRecords { get; set; }
            public bool ThrowTransientOnFields { get; set; }
            public RepositoryOpenRequest LastRequest { get; private set; }
            public FakeSource Source { get; private set; }

            public Task<IOpenRepositorySource> OpenAsync(RepositoryOpenRequest request, CancellationToken cancellationToken = default)
            {
                OpenCount++;
                LastRequest = request;
                Source = new FakeSource(ThrowOnFields, request.PersistedIndex?.Records, DuplicateRecords, ThrowTransientOnFields);
                return Task.FromResult<IOpenRepositorySource>(Source);
            }
        }

        private sealed class FakeSource : IOpenRepositorySource
        {
            private static readonly Guid ItemId = Guid.Parse("11111111-1111-1111-1111-111111111111");
            private static readonly Guid TemplateId = Guid.Parse("22222222-2222-2222-2222-222222222222");
            private readonly bool throwOnFields;
            private readonly bool throwTransientOnFields;
            private int fieldLoadCount;
            private int disposeCount;

            public FakeSource(
                bool throwOnFields,
                IReadOnlyList<ProviderIndexRecord> records,
                bool duplicateRecords = false,
                bool throwTransientOnFields = false)
            {
                this.throwOnFields = throwOnFields;
                this.throwTransientOnFields = throwTransientOnFields;
                var configuredRecords = records ?? new[]
                {
                    new ProviderIndexRecord(
                        ItemId,
                        Guid.Empty,
                        TemplateId,
                        "Home",
                        "/sitecore/content/Home",
                        new ProviderItemLocator("memory", "home"))
                };
                IndexRecords = duplicateRecords
                    ? configuredRecords.Concat(new[] { configuredRecords[0] }).ToArray()
                    : configuredRecords;
            }

            public int FieldLoadCount => Volatile.Read(ref fieldLoadCount);
            public int DisposeCount => Volatile.Read(ref disposeCount);
            public RepositoryIdentity Identity { get; } = new RepositoryIdentity("fake", "memory", "1");
            public RepositoryCapabilities Capabilities { get; } = new RepositoryCapabilities();
            public IReadOnlyList<ProviderIndexRecord> IndexRecords { get; }

            public ValueTask<IItemFields> LoadFieldsAsync(ProviderItemLocator locator, CancellationToken cancellationToken = default)
            {
                Interlocked.Increment(ref fieldLoadCount);
                if (throwTransientOnFields)
                    throw new InvalidOperationException("Transient provider failure.");
                if (throwOnFields)
                    throw new RepositoryFormatException("Malformed fields.");
                return new ValueTask<IItemFields>(ItemFieldSnapshot.FromContainer(
                    new FieldContainer().SetShared("Title", "Home")));
            }

            public ValueTask<string> LoadBlobValueAsync(ProviderItemLocator locator, string language = null, int? version = null, CancellationToken cancellationToken = default)
                => new ValueTask<string>((string)null);

            public ValueTask DisposeAsync()
            {
                Interlocked.Increment(ref disposeCount);
                return default;
            }
        }
    }
}
