using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.V3.Caching;
using Nevnet.Sitecore.Migration.Runtime.V3.Repository;
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Runtime.Tests.Repository
{
    public sealed class RuntimeItemRepositoryTests
    {
        private static readonly Guid RootId = Guid.Parse("10000000-0000-0000-0000-000000000000");
        private static readonly Guid AlphaId = Guid.Parse("20000000-0000-0000-0000-000000000000");
        private static readonly Guid AlphaChildId = Guid.Parse("21000000-0000-0000-0000-000000000000");
        private static readonly Guid BetaId = Guid.Parse("30000000-0000-0000-0000-000000000000");
        private static readonly Guid BetaChildId = Guid.Parse("31000000-0000-0000-0000-000000000000");
        private static readonly Guid FolderTemplateId = Guid.Parse("F0000000-0000-0000-0000-000000000000");
        private static readonly Guid PageTemplateId = Guid.Parse("F1000000-0000-0000-0000-000000000000");

        public static IEnumerable<object[]> ScopeCases()
        {
            yield return new object[] { ItemScope.RootOnly, new[] { "Home" } };
            yield return new object[] { ItemScope.ChildrenOnly, new[] { "Alpha", "Beta" } };
            yield return new object[] { ItemScope.DescendantsOnly, new[] { "Alpha", "Alpha Child", "Beta", "Beta Child" } };
            yield return new object[] { ItemScope.RootAndChildren, new[] { "Home", "Alpha", "Beta" } };
            yield return new object[] { ItemScope.RootAndDescendants, new[] { "Home", "Alpha", "Alpha Child", "Beta", "Beta Child" } };
        }

        [Theory]
        [MemberData(nameof(ScopeCases))]
        public void QuerySupportsEveryScopeInStableParentFirstOrder(
            ItemScope scope,
            string[] expectedNames)
        {
            var repository = CreateRepository();
            var pathScope = Scope(ItemRoot.FromId(RootId), scope);
            var query = new ItemQuery { Scopes = new[] { pathScope } };
            var results = repository.ExecuteQuery(query);

            Assert.Equal(expectedNames, results.Select(result => result.Item.Name));
            Assert.Same(query, results.Query);
            Assert.Same(repository, results.Repository);
            Assert.Equal(expectedNames.Length, results.Count);
            Assert.Equal(
                Enumerable.Range(0, expectedNames.Length).Select(value => (long)value),
                results.Select(result => result.Sequence));
            Assert.All(results, result => Assert.Equal(0, result.ScopeIndex));
            Assert.All(results, result => Assert.Equal(0, result.PathIndex));
            Assert.All(results, result => Assert.Equal(RootId, result.RootItem.Id));
        }

        [Fact]
        public void FindUsesCanonicalCaseInsensitivePathsAndCanonicalInstances()
        {
            var repository = CreateRepository();

            var byId = repository.FindById(AlphaChildId);
            var byPath = repository.FindByPath("  \\SITECORE\\CONTENT\\HOME\\ALPHA\\ALPHA CHILD\\  ");

            Assert.Same(byId, byPath);
            Assert.Equal("/sitecore/content/Home/Alpha/Alpha Child", byPath.Path);
            Assert.Null(repository.FindById(Guid.NewGuid()));
            Assert.Null(repository.FindByPath("/sitecore/content/Home/Missing"));
        }

        [Fact]
        public void DetachedQueryCanExecuteAgainstMultipleRepositories()
        {
            var query = ItemQuery.Create()
                .Path("/sitecore/content/Home/Alpha")
                    .RootAndDescendants()
                .Build();
            var source = new RuntimeItemRepository("source", CreateSource());
            var target = new RuntimeItemRepository("target", CreateSource());

            var sourceResults = source.ExecuteQuery(query);
            var targetResults = target.ExecuteQuery(query);

            Assert.Same(query, sourceResults.Query);
            Assert.Same(query, targetResults.Query);
            Assert.Same(source, sourceResults.Repository);
            Assert.Same(target, targetResults.Repository);
            Assert.Equal(new[] { "source", "source" }, sourceResults.Select(result => result.Item.RepositoryAlias));
            Assert.Equal(new[] { "target", "target" }, targetResults.Select(result => result.Item.RepositoryAlias));
        }

        [Fact]
        public void PathScopeSupportsMultipleOrderedPaths()
        {
            var repository = CreateRepository();
            var query = ItemQuery.Create()
                .Path("/sitecore/content/Home/Alpha", "/sitecore/content/Home/Beta")
                    .RootAndDescendants()
                .Build();

            var results = repository.ExecuteQuery(query);

            Assert.Equal(new[] { AlphaId, AlphaChildId, BetaId, BetaChildId }, results.Select(result => result.Item.Id));
            Assert.All(results, result => Assert.Equal(0, result.ScopeIndex));
            Assert.Equal(new[] { 0, 0, 1, 1 }, results.Select(result => result.PathIndex));
            Assert.Equal(new[] { AlphaId, AlphaId, BetaId, BetaId }, results.Select(result => result.RootItem.Id));
        }

        [Fact]
        public void QueryAppliesLocalExclusionsFiltersAndPredicatesBeforeGrouping()
        {
            var first = new ItemPathScope
            {
                Roots = new[] { ItemRoot.FromPath("/sitecore/content/Home") },
                Scope = ItemScope.RootAndDescendants,
                Exclusions = new[]
                {
                    new ItemExclusionScope
                    {
                        Roots = new[] { ItemRoot.FromPath("/sitecore/content/Home/Alpha") },
                        Scope = ItemScope.RootAndDescendants
                    }
                },
                Filter = ItemMetadataFilter.TemplateIn(PageTemplateId),
                Predicate = item => item.Name.EndsWith("Child", StringComparison.Ordinal)
            };
            var second = Scope(
                ItemRoot.FromPath("/sitecore/content/Home/Alpha/Alpha Child"),
                ItemScope.RootOnly);
            var query = new ItemQuery
            {
                Scopes = new[] { first, second },
                Filter = new ItemMetadataFilter
                {
                    ExcludeItemIds = new[] { Guid.NewGuid() }
                },
                Predicate = item => !item.Name.StartsWith("__", StringComparison.Ordinal)
            };
            var repository = CreateRepository();

            var results = repository.ExecuteQuery(query);

            Assert.Equal(new[] { BetaChildId, AlphaChildId }, results.Select(result => result.Item.Id));
            Assert.Equal(new[] { 0, 1 }, results.Select(result => result.ScopeIndex));
            Assert.Equal(new[] { 0, 0 }, results.Select(result => result.PathIndex));
            Assert.Equal(new long[] { 0, 1 }, results.Select(result => result.Sequence));
            Assert.Equal(new[] { RootId, AlphaChildId }, results.Select(result => result.RootItem.Id));
        }

        [Fact]
        public void ExclusionScopeSupportsMultiplePathsAndMetadataFiltering()
        {
            var repository = CreateRepository();
            var query = ItemQuery.Create()
                .Path("/sitecore/content/Home")
                    .RootAndDescendants()
                    .ExcludePath(
                        "/sitecore/content/Home/Alpha",
                        "/sitecore/content/Home/Beta")
                        .RootAndDescendants()
                        .Where(item => item.TemplateId == PageTemplateId)
                .Build();

            var results = repository.ExecuteQuery(query);

            Assert.Equal(new[] { RootId, AlphaId, BetaId }, results.Select(result => result.Item.Id));
        }

        [Fact]
        public void OmittedTraversalDefaultsToCompleteSubtrees()
        {
            var repository = CreateRepository();
            var query = ItemQuery.Create()
                .Path("/sitecore/content/Home")
                    .ExcludePath("/sitecore/content/Home/Alpha")
                .Build();

            var results = repository.ExecuteQuery(query);

            Assert.Equal(new[] { RootId, BetaId, BetaChildId }, results.Select(result => result.Item.Id));
        }

        [Fact]
        public void QueryAllowsLocalExclusionToBeReincludedByLaterScope()
        {
            var query = new ItemQuery
            {
                Scopes = new[]
                {
                    new ItemPathScope
                    {
                        Roots = new[] { ItemRoot.FromPath("/sitecore/content/Home") },
                        Scope = ItemScope.RootAndDescendants,
                        Exclusions = new[]
                        {
                            new ItemExclusionScope
                            {
                                Roots = new[] { ItemRoot.FromPath("/sitecore/content/Home/Alpha") },
                                Scope = ItemScope.RootAndDescendants
                            }
                        }
                    },
                    Scope(ItemRoot.FromPath("/sitecore/content/Home/Alpha"), ItemScope.RootAndDescendants)
                }
            };
            var repository = CreateRepository();

            var results = repository.ExecuteQuery(query);

            Assert.Equal(
                new[] { RootId, BetaId, BetaChildId, AlphaId, AlphaChildId },
                results.Select(result => result.Item.Id));
            Assert.Equal(new[] { 0, 0, 0, 1, 1 }, results.Select(result => result.ScopeIndex));
        }

        [Fact]
        public void StructuredFilterAppliesEveryConfiguredConstraintCaseInsensitively()
        {
            var repository = CreateRepository();
            var matching = new ItemQuery
            {
                Scopes = new[] { Scope(ItemRoot.FromPath("/sitecore/content/Home"), ItemScope.RootAndDescendants) },
                Filter = new ItemMetadataFilter
                {
                    IncludeItemIds = new[] { BetaChildId },
                    ExcludeItemIds = new[] { AlphaChildId },
                    IncludeTemplateIds = new[] { PageTemplateId },
                    ExcludeTemplateIds = new[] { FolderTemplateId },
                    NameEquals = "BETA CHILD",
                    PathEquals = "\\SITECORE\\CONTENT\\HOME\\BETA\\BETA CHILD\\"
                }
            };

            var result = repository.ExecuteQuery(matching).Single();

            Assert.Equal(BetaChildId, result.Item.Id);

            var excluded = new ItemQuery
            {
                Scopes = matching.Scopes,
                Filter = new ItemMetadataFilter { ExcludeItemIds = new[] { BetaChildId } }
            };
            Assert.DoesNotContain(repository.ExecuteQuery(excluded), context => context.Item.Id == BetaChildId);
        }

        [Fact]
        public void DuplicatePoliciesPreserveKeepFirstOrThrow()
        {
            var scopes = new[]
            {
                new ItemPathScope
                {
                    Roots = new[]
                    {
                        ItemRoot.FromPath("/sitecore/content/Home"),
                        ItemRoot.FromPath("/sitecore/content/Home/Alpha")
                    },
                    Scope = ItemScope.RootAndDescendants
                }
            };
            var repository = CreateRepository();

            var preserved = repository.ExecuteQuery(new ItemQuery
            {
                Scopes = scopes,
                DuplicateHandling = DuplicateItemHandling.Preserve
            });
            var first = repository.ExecuteQuery(new ItemQuery
            {
                Scopes = scopes,
                DuplicateHandling = DuplicateItemHandling.FirstMatch
            });

            Assert.Equal(2, preserved.Count(result => result.Item.Id == AlphaId));
            Assert.Single(first, result => result.Item.Id == AlphaId);
            Assert.Equal(new long[] { 0, 1, 2, 3, 4 }, first.Select(result => result.Sequence));

            var exception = Assert.Throws<InvalidOperationException>(() => repository.ExecuteQuery(new ItemQuery
            {
                Scopes = scopes,
                DuplicateHandling = DuplicateItemHandling.Throw
            }));

            Assert.Contains("scope 0, path 0", exception.Message);
            Assert.Contains("scope 0, path 1", exception.Message);
        }

        [Fact]
        public void ExclusionMustDescendFromAPathInItsScope()
        {
            var repository = CreateRepository();
            var query = ItemQuery.Create()
                .Path("/sitecore/content/Home/Alpha")
                    .RootAndDescendants()
                    .ExcludePath("/sitecore/content/Home/Beta")
                        .RootAndDescendants()
                .Build();
            var exception = Assert.Throws<ArgumentException>(() => repository.ExecuteQuery(query));

            Assert.Contains("at least one root", exception.Message);
        }

        [Fact]
        public async Task ContextDelegatesFieldAndBlobReadsUsingProviderLocator()
        {
            var source = CreateSource();
            var repository = new RuntimeItemRepository("source", source);
            var query = ItemQuery.Create()
                .Path("/sitecore/content/Home/Alpha")
                    .RootOnly()
                .Build();
            var context = repository.ExecuteQuery(query).Single();

            var fields = await context.GetFieldsAsync(FieldReadOptions.RefreshCache);
            var blob = await context.GetBlobValueAsync("en", 2);

            Assert.Equal("provider fields", fields.GetShared("Title"));
            Assert.Equal("blob:alpha:en:2", blob);
            Assert.Equal("alpha", source.LastFieldLocator.Value);
            Assert.Equal("alpha", source.LastBlobLocator.Value);
            Assert.Equal("en", source.LastBlobLanguage);
            Assert.Equal(2, source.LastBlobVersion);
        }

        [Fact]
        public async Task RepositoryPassesItemLocatorAndReadOptionsToFieldReader()
        {
            var source = CreateSource();
            var reader = new RecordingFieldReader();
            var repository = new RuntimeItemRepository("source", source, reader);

            var fields = await repository.GetFieldsAsync(AlphaId, FieldReadOptions.BypassCache);

            Assert.Equal("reader fields", fields.GetShared("Title"));
            Assert.Equal(AlphaId, reader.ItemId);
            Assert.Equal("alpha", reader.Locator.Value);
            Assert.Same(FieldReadOptions.BypassCache, reader.Options);
            Assert.Null(source.LastFieldLocator);
        }

        [Fact]
        public async Task DisposalHonorsSourceOwnership()
        {
            var ownedSource = CreateSource();
            var borrowedSource = CreateSource();
            var owned = new RuntimeItemRepository("owned", ownedSource);
            var borrowed = new RuntimeItemRepository("borrowed", borrowedSource, false);

            await owned.DisposeAsync();
            await owned.DisposeAsync();
            await borrowed.DisposeAsync();

            Assert.Equal(1, ownedSource.DisposeCalls);
            Assert.Equal(0, borrowedSource.DisposeCalls);
            Assert.Throws<ObjectDisposedException>(() => owned.FindById(RootId));
            Assert.Throws<ObjectDisposedException>(() => borrowed.FindById(RootId));
        }

        [Fact]
        public void ConstructorRejectsDuplicateIdentityAndParentCycles()
        {
            var duplicatePathRecords = Records().Concat(new[]
            {
                Record(Guid.NewGuid(), RootId, PageTemplateId, "Duplicate", "/SITECORE/content/home/alpha", "duplicate")
            }).ToArray();
            var duplicateSource = new FakeOpenRepositorySource(duplicatePathRecords);

            var duplicate = Assert.Throws<RepositoryFormatException>(
                () => new RuntimeItemRepository("source", duplicateSource));
            Assert.Contains("duplicate item path", duplicate.Message, StringComparison.OrdinalIgnoreCase);

            var duplicateIdSource = new FakeOpenRepositorySource(Records().Concat(new[]
            {
                Record(AlphaId, RootId, PageTemplateId, "Duplicate ID", "/sitecore/content/Home/Duplicate ID", "duplicate-id")
            }).ToArray());
            var duplicateId = Assert.Throws<RepositoryFormatException>(
                () => new RuntimeItemRepository("source", duplicateIdSource));
            Assert.Contains("duplicate item ID", duplicateId.Message, StringComparison.OrdinalIgnoreCase);

            var firstId = Guid.Parse("A0000000-0000-0000-0000-000000000000");
            var secondId = Guid.Parse("A1000000-0000-0000-0000-000000000000");
            var cycleSource = new FakeOpenRepositorySource(new[]
            {
                Record(firstId, secondId, FolderTemplateId, "First", "/sitecore/content/First", "first"),
                Record(secondId, firstId, FolderTemplateId, "Second", "/sitecore/content/Second", "second")
            });

            var cycle = Assert.Throws<RepositoryFormatException>(
                () => new RuntimeItemRepository("source", cycleSource));
            Assert.Contains("parent cycle", cycle.Message, StringComparison.OrdinalIgnoreCase);
        }

        private static RuntimeItemRepository CreateRepository()
        {
            return new RuntimeItemRepository("source", CreateSource());
        }

        private static ItemPathScope Scope(ItemRoot root, ItemScope scope)
        {
            return new ItemPathScope
            {
                Roots = new[] { root },
                Scope = scope
            };
        }

        private static FakeOpenRepositorySource CreateSource()
        {
            return new FakeOpenRepositorySource(Records());
        }

        private static IReadOnlyList<ProviderIndexRecord> Records()
        {
            return new[]
            {
                Record(BetaChildId, BetaId, PageTemplateId, "Beta Child", "/sitecore/content/Home/Beta/Beta Child", "beta-child"),
                Record(RootId, Guid.Empty, FolderTemplateId, "Home", "/sitecore/content/Home/", "home"),
                Record(AlphaChildId, AlphaId, PageTemplateId, "Alpha Child", "/sitecore/content/Home/Alpha/Alpha Child", "alpha-child"),
                Record(BetaId, RootId, FolderTemplateId, "Beta", "/sitecore/content/Home/Beta", "beta"),
                Record(AlphaId, RootId, FolderTemplateId, "Alpha", "/sitecore/content/Home/Alpha", "alpha")
            };
        }

        private static ProviderIndexRecord Record(
            Guid id,
            Guid parentId,
            Guid templateId,
            string name,
            string path,
            string locator)
        {
            return new ProviderIndexRecord(
                id,
                parentId,
                templateId,
                name,
                path,
                new ProviderItemLocator("test", locator));
        }

        private sealed class FakeOpenRepositorySource : IOpenRepositorySource
        {
            internal FakeOpenRepositorySource(IReadOnlyList<ProviderIndexRecord> records)
            {
                IndexRecords = records;
            }

            public RepositoryIdentity Identity { get; } = new RepositoryIdentity("test", "test-corpus", "1");
            public RepositoryCapabilities Capabilities { get; } = RepositoryCapabilities.Default;
            public IReadOnlyList<ProviderIndexRecord> IndexRecords { get; }
            internal ProviderItemLocator LastFieldLocator { get; private set; }
            internal ProviderItemLocator LastBlobLocator { get; private set; }
            internal string LastBlobLanguage { get; private set; }
            internal int? LastBlobVersion { get; private set; }
            internal int DisposeCalls { get; private set; }

            public ValueTask<IItemFields> LoadFieldsAsync(
                ProviderItemLocator locator,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                LastFieldLocator = locator;
                return new ValueTask<IItemFields>(ItemFieldSnapshot.FromContainer(
                    new FieldContainer().SetShared("Title", "provider fields")));
            }

            public ValueTask<string> LoadBlobValueAsync(
                ProviderItemLocator locator,
                string language = null,
                int? version = null,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                LastBlobLocator = locator;
                LastBlobLanguage = language;
                LastBlobVersion = version;
                return new ValueTask<string>($"blob:{locator.Value}:{language}:{version}");
            }

            public ValueTask DisposeAsync()
            {
                DisposeCalls++;
                return default;
            }
        }

        private sealed class RecordingFieldReader : IRepositoryFieldReader
        {
            internal Guid ItemId { get; private set; }
            internal ProviderItemLocator Locator { get; private set; }
            internal FieldReadOptions Options { get; private set; }

            public ValueTask<IItemFields> ReadAsync(
                Guid itemId,
                ProviderItemLocator locator,
                FieldReadOptions options,
                CancellationToken cancellationToken)
            {
                ItemId = itemId;
                Locator = locator;
                Options = options;
                return new ValueTask<IItemFields>(ItemFieldSnapshot.FromContainer(
                    new FieldContainer().SetShared("Title", "reader fields")));
            }
        }
    }
}
