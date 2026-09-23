using System;
using System.Collections.Generic;
using Nevnet.Sitecore.Migration.Sdk;
using Xunit;

namespace Nevnet.Sitecore.Migration.Sdk.Tests
{
    public sealed class QueryContractTests
    {
        [Fact]
        public void BuilderCreatesExplicitPathAndExclusionScopes()
        {
            var firstTemplate = Guid.NewGuid();
            var secondTemplate = Guid.NewGuid();

            var query = ItemQuery.Create()
                .Path("/sitecore/content/Home", "/sitecore/content/Shared")
                    .RootAndDescendants()
                    .Where(item => item.TemplateId == firstTemplate)
                    .ExcludePath(
                        "/sitecore/content/Home/Archive",
                        "/sitecore/content/Shared/System")
                        .RootAndDescendants()
                        .Where(item => item.Name == "Archive")
                .Path("/sitecore/media library/Project")
                    .ChildrenOnly()
                    .Where(item => item.TemplateId == secondTemplate)
                .WhereAll(item => !item.Name.StartsWith("__", StringComparison.Ordinal))
                .Build();

            Assert.Equal(2, query.Scopes.Count);
            Assert.Equal(2, query.Scopes[0].Roots.Count);
            Assert.Single(query.Scopes[0].Exclusions);
            Assert.Equal(2, query.Scopes[0].Exclusions[0].Roots.Count);
            Assert.Empty(query.Scopes[1].Exclusions);
            Assert.True(query.Scopes[0].Predicate(Item(firstTemplate, "Page")));
            Assert.False(query.Scopes[0].Predicate(Item(secondTemplate, "Page")));
            Assert.True(query.Scopes[0].Exclusions[0].Predicate(Item(firstTemplate, "Archive")));
            Assert.False(query.Scopes[0].Exclusions[0].Predicate(Item(firstTemplate, "Current")));
            Assert.True(query.Scopes[1].Predicate(Item(secondTemplate, "Image")));
            Assert.False(query.Predicate(Item(firstTemplate, "__Standard Values")));
        }

        [Fact]
        public void BuildReturnsSnapshotIndependentOfLaterBuilderChanges()
        {
            var builder = ItemQuery.Create().Path("/sitecore/content/Home").RootOnly();
            var first = builder.Build();

            builder.ExcludePath("/sitecore/content/Home/Child").RootOnly();
            var second = builder.Build();

            Assert.Empty(first.Scopes[0].Exclusions);
            Assert.Single(second.Scopes[0].Exclusions);
        }

        [Fact]
        public void PathAndExclusionDefaultToRootAndDescendantsImmediately()
        {
            var builder = ItemQuery.Create();
            var pathScope = builder.Path("/sitecore/content/Home");

            pathScope.ExcludePath("/sitecore/content/Home/Archive");
            var query = pathScope.Build();

            Assert.Equal(ItemScope.RootAndDescendants, query.Scopes[0].Scope);
            Assert.Equal(ItemScope.RootAndDescendants, query.Scopes[0].Exclusions[0].Scope);

            var directPathScope = new ItemPathScope();
            var directExclusionScope = new ItemExclusionScope();
            Assert.Equal(ItemScope.RootAndDescendants, directPathScope.Scope);
            Assert.Equal(ItemScope.RootAndDescendants, directExclusionScope.Scope);
        }

        [Fact]
        public void ExplicitTraversalReplacesTheDefault()
        {
            var query = ItemQuery.Create()
                .Path("/sitecore/content/Home")
                    .DescendantsOnly()
                    .ExcludePath("/sitecore/content/Home/Archive")
                        .RootOnly()
                .Build();

            Assert.Equal(ItemScope.DescendantsOnly, query.Scopes[0].Scope);
            Assert.Equal(ItemScope.RootOnly, query.Scopes[0].Exclusions[0].Scope);
        }

        [Fact]
        public void IndexedItemIdentityIncludesRepositoryAlias()
        {
            var id = Guid.NewGuid();
            var source = Item(Guid.NewGuid(), "Page", id, "source");
            var same = Item(Guid.NewGuid(), "Renamed", id, "SOURCE");
            var target = Item(source.TemplateId, "Page", id, "target");

            Assert.Equal(source, same);
            Assert.NotEqual(source, target);
        }

        [Fact]
        public void StructuredQueryRoundTripsThroughJson()
        {
            var query = ItemQuery.Create()
                .Path("/sitecore/content/Home", "/sitecore/content/Shared")
                    .RootAndDescendants()
                    .ExcludePath(
                        "/sitecore/content/Home/Archive",
                        "/sitecore/content/Shared/System")
                        .RootAndDescendants()
                        .Where(ItemMetadataFilter.TemplateIn(Guid.Parse("22222222-2222-2222-2222-222222222222")))
                .WhereAll(ItemMetadataFilter.TemplateIn(Guid.Parse("11111111-1111-1111-1111-111111111111")))
                .DistinctItems()
                .Build();

            var roundTrip = ItemQueryJson.Deserialize(ItemQueryJson.Serialize(query));

            Assert.Single(roundTrip.Scopes);
            Assert.Equal(2, roundTrip.Scopes[0].Roots.Count);
            Assert.Single(roundTrip.Scopes[0].Exclusions);
            Assert.Equal(2, roundTrip.Scopes[0].Exclusions[0].Roots.Count);
            Assert.Single(roundTrip.Scopes[0].Exclusions[0].Filter.IncludeTemplateIds);
            Assert.Equal(DuplicateItemHandling.FirstMatch, roundTrip.DuplicateHandling);
            Assert.Single(roundTrip.Filter.IncludeTemplateIds);
        }

        [Fact]
        public void QueryJsonRejectsOpaquePredicates()
        {
            var query = ItemQuery.Create()
                .Path("/sitecore/content/Home")
                .RootOnly()
                .WhereAll(item => true)
                .Build();

            var exception = Assert.Throws<InvalidOperationException>(() => ItemQueryJson.Serialize(query));
            Assert.Contains("cannot be serialized", exception.Message);
        }

        [Fact]
        public void CanonicalQueryValuesDefensivelyFreezeInputCollections()
        {
            var originalTemplate = Guid.NewGuid();
            var replacements = new[] { originalTemplate };
            var roots = new[] { ItemRoot.FromPath("/sitecore/content/Home") };
            var scopes = new[]
            {
                new ItemPathScope { Roots = roots, Scope = ItemScope.RootOnly }
            };
            var query = new ItemQuery
            {
                Scopes = scopes,
                Filter = new ItemMetadataFilter { IncludeTemplateIds = replacements }
            };

            replacements[0] = Guid.NewGuid();
            roots[0] = ItemRoot.FromPath("/sitecore/content/Other");
            scopes[0] = new ItemPathScope
            {
                Roots = new[] { ItemRoot.FromPath("/sitecore/content/Other") },
                Scope = ItemScope.RootOnly
            };

            Assert.Equal(originalTemplate, Assert.Single(query.Filter.IncludeTemplateIds));
            Assert.Equal("/sitecore/content/Home", Assert.Single(Assert.Single(query.Scopes).Roots).Path);
            Assert.False(query.Scopes is ItemPathScope[]);
            Assert.False(query.Scopes[0].Roots is ItemRoot[]);
            Assert.False(query.Filter.IncludeTemplateIds is Guid[]);
            Assert.Throws<NotSupportedException>(() => ((IList<ItemPathScope>)query.Scopes)[0] = scopes[0]);
        }

        private static IndexedItem Item(Guid templateId, string name, Guid? id = null, string alias = "source")
        {
            return new IndexedItem(alias, id ?? Guid.NewGuid(), Guid.NewGuid(), templateId, name, "/sitecore/" + name);
        }
    }
}
