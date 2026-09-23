using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Reflection;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Sdk.Tests
{
    public sealed class FieldContainerV3Tests
    {
        [Fact]
        public void NullValuesDoNotMutateAnyScope()
        {
            var fields = new FieldContainer()
                .SetShared("Shared", null)
                .SetUnversioned("en", "Unversioned", null)
                .SetVersioned("en", 1, "Versioned", null);

            Assert.True(fields.IsEmpty);
        }

        [Fact]
        public void EmptyStringRemainsAValueAndResetIsExplicit()
        {
            var fields = new FieldContainer()
                .SetShared("Empty", string.Empty)
                .ResetUnversioned("en", "Tracking")
                .ResetLatestVersion("en", "Text");

            Assert.Equal(string.Empty, fields.GetShared("Empty"));
            Assert.Equal(FieldContainer.ResetValue, fields.GetUnversioned("en", "Tracking"));
            Assert.Equal(FieldContainer.ResetValue, fields.GetVersioned("en", FieldContainer.LatestVersionKey, "Text"));
        }

        [Fact]
        public void RemoveOmitsAValueWithoutEmittingReset()
        {
            var fields = new FieldContainer()
                .SetShared("Title", "A")
                .SetPublishedVersion("en", "Text", "B")
                .RemoveShared("Title")
                .RemovePublishedVersion("en", "Text");

            Assert.True(fields.IsEmpty);
        }

        [Fact]
        public void GetValueNeverFallsBackToAnotherLanguage()
        {
            var fields = new FieldContainer()
                .SetUnversioned("da", "Title", "Danish")
                .SetVersioned("da", 2, "Text", "Latest Danish");

            Assert.Null(fields.GetValue("Title"));
            Assert.Null(fields.GetValue("Title", "en"));
            Assert.Null(fields.GetValue("Text", "en"));
            Assert.Equal("Latest Danish", fields.GetValue("Text", "da"));
        }

        [Fact]
        public void GetLatestVersionConsidersOnlyNumericSourceVersions()
        {
            var fields = new FieldContainer()
                .SetVersioned("en", 2, "Title", "Two")
                .SetVersioned("en", 10, "Title", "Ten")
                .SetLatestVersion("en", "Title", "Wire target");

            Assert.Equal("Ten", fields.GetLatestVersion("en", "Title"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void StructuralAddressesFailFast(string address)
        {
            Assert.Throws<ArgumentException>(() => new FieldContainer().SetShared(address, "value"));
            Assert.Throws<ArgumentException>(() => new FieldContainer().SetUnversioned(address, "field", "value"));
            Assert.Throws<ArgumentException>(() => new FieldContainer().SetVersioned("en", address, "field", "value"));
        }

        [Fact]
        public void PublishedProjectionUsesSnapshotPublicationMetadataWithoutContext()
        {
            var snapshot = ItemFieldSnapshot.FromContainer(
                new FieldContainer()
                    .SetVersioned("en", 1, "Title", "Draft")
                    .SetVersioned("en", 2, "Title", "Final"),
                new Dictionary<string, string> { ["en"] = "2" });

            var projected = snapshot.Project().Published().NormalizeToPublished().Build();

            Assert.Equal("Final", projected.GetVersioned("en", FieldContainer.PublishedVersionKey, "Title"));
            Assert.Equal("2", projected.GetVersioned("en", FieldContainer.PublishedVersionKey, "__SrcVer"));
        }

        [Fact]
        public void LatestProjectionNormalizedToFirstUsesLatestSourceForEveryLanguage()
        {
            var projected = CreateMultilingualSnapshot()
                .Project()
                .Latest()
                .NormalizeToFirst()
                .Build();

            AssertNormalizedVersion(projected, "en", FieldContainer.FirstVersionKey, "English 3", "3");
            AssertNormalizedVersion(projected, "fr-CA", FieldContainer.FirstVersionKey, "French 5", "5");
            AssertNormalizedVersion(projected, "da", FieldContainer.FirstVersionKey, "Danish 4", "4");
            Assert.Equal("shared", projected.GetShared("Shared"));
            Assert.Equal("French", projected.GetUnversioned("fr-CA", "Language"));
        }

        [Fact]
        public void FirstProjectionNormalizedToLatestUsesFirstSourceForEveryLanguage()
        {
            var projected = CreateMultilingualSnapshot()
                .Project()
                .First()
                .NormalizeToLatest()
                .Build();

            AssertNormalizedVersion(projected, "en", FieldContainer.LatestVersionKey, "English 1", "1");
            AssertNormalizedVersion(projected, "fr-CA", FieldContainer.LatestVersionKey, "French 2", "2");
            AssertNormalizedVersion(projected, "da", FieldContainer.LatestVersionKey, "Danish 4", "4");
        }

        [Fact]
        public void PublishedProjectionNormalizedToPublishedIncludesOnlyPublishedLanguageVersions()
        {
            var projected = CreateMultilingualSnapshot()
                .Project()
                .Published()
                .NormalizeToPublished()
                .Build();

            AssertNormalizedVersion(projected, "en", FieldContainer.PublishedVersionKey, "English 2", "2");
            AssertNormalizedVersion(projected, "fr-CA", FieldContainer.PublishedVersionKey, "French 5", "5");
            Assert.False(projected.Versioned.ContainsKey("da"));

            // Publication metadata selects versioned content. Shared and unversioned
            // values remain available unless the projection filters their language.
            Assert.Equal("shared", projected.GetShared("Shared"));
            Assert.Equal("Danish", projected.GetUnversioned("da", "Language"));
        }

        [Theory]
        [InlineData(FieldContainer.FirstVersionKey)]
        [InlineData(FieldContainer.LatestVersionKey)]
        public void PublishedProjectionCanNormalizePublishedSourcesToAnotherWireTarget(string targetVersion)
        {
            var projection = CreateMultilingualSnapshot().Project().Published();
            var projected = string.Equals(targetVersion, FieldContainer.FirstVersionKey, StringComparison.Ordinal)
                ? projection.NormalizeToFirst().Build()
                : projection.NormalizeToLatest().Build();

            AssertNormalizedVersion(projected, "en", targetVersion, "English 2", "2");
            AssertNormalizedVersion(projected, "fr-CA", targetVersion, "French 5", "5");
            Assert.False(projected.Versioned.ContainsKey("da"));
        }

        [Fact]
        public void PublishedProjectionOmitsLanguagesWithMissingOrInvalidPublicationMetadata()
        {
            var snapshot = ItemFieldSnapshot.FromContainer(
                CreateMultilingualFields(),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["en"] = "99",
                    ["fr-CA"] = "5"
                });

            var projected = snapshot.Project().Published().NormalizeToPublished().Build();

            Assert.False(projected.Versioned.ContainsKey("en"));
            AssertNormalizedVersion(projected, "fr-CA", FieldContainer.PublishedVersionKey, "French 5", "5");
            Assert.False(projected.Versioned.ContainsKey("da"));
        }

        [Fact]
        public void PublishedProjectionAppliesLanguageFilterBeforePublicationSelection()
        {
            var projected = CreateMultilingualSnapshot()
                .Project()
                .ForLanguages("en")
                .Published()
                .NormalizeToPublished()
                .Build();

            AssertNormalizedVersion(projected, "en", FieldContainer.PublishedVersionKey, "English 2", "2");
            Assert.Single(projected.Versioned);
            Assert.Single(projected.Unversioned);
            Assert.Equal("English", projected.GetUnversioned("en", "Language"));
        }

        [Fact]
        public void NormalizationRejectsMoreThanOneSelectedVersionPerLanguage()
        {
            var projection = (FieldContainerBuilder)CreateMultilingualSnapshot().Project();

            var exception = Assert.Throws<InvalidOperationException>(() => projection.NormalizeToFirst().Build());

            Assert.Contains("require each language to contain exactly one version", exception.Message);
            Assert.Contains("Call Latest(), First(), or Published() first", exception.Message);
        }

        [Fact]
        public void ExactSubsetProjectionCanBuildWithoutSelectingFirstLatestOrPublished()
        {
            var snapshot = ItemFieldSnapshot.FromContainer(
                new FieldContainer()
                    .SetVersioned("en", 1, "Title", "One")
                    .SetVersioned("en", 2, "Title", "Two")
                    .SetVersioned("da", 1, "Title", "Danish"));

            var projected = snapshot.Project().ForLanguage("en", 2).Build();

            Assert.Null(projected.GetVersioned("en", 1, "Title"));
            Assert.Equal("Two", projected.GetVersioned("en", 2, "Title"));
            Assert.Null(projected.GetVersioned("da", 1, "Title"));
        }

        [Fact]
        public async Task BlobResolutionPreservesUppercaseMediaIdentifierFormat()
        {
            var item = new IndexedItem(
                "source",
                Guid.Parse("abcdefab-cdef-abcd-efab-cdefabcdefab"),
                Guid.Empty,
                Guid.NewGuid(),
                "Media",
                "/sitecore/media library/Media");
            var context = new BlobContext(item, Convert.ToBase64String(new byte[] { 1, 2, 3 }));

            var resolved = await new FieldContainer()
                .SetShared("Blob", FieldContainer.BlobSentinel)
                .ResolveBlobSentinelsAsync(context);

            Assert.StartsWith("/-/media/ABCDEFABCDEFABCDEFABCDEFABCDEFAB.ashx?md5=", resolved.GetShared("Blob"));
        }

        private sealed class BlobContext : IItemContext
        {
            private readonly string blob;

            public BlobContext(IndexedItem item, string blob)
            {
                Item = item;
                RootItem = item;
                this.blob = blob;
            }

            public IndexedItem Item { get; }
            public IndexedItem RootItem { get; }
            public IItemRepository Repository => null;
            public int ScopeIndex => 0;
            public int PathIndex => 0;
            public long Sequence => 0;
            public ValueTask<IItemFields> GetFieldsAsync(FieldReadOptions options = null, CancellationToken cancellationToken = default)
                => throw new NotSupportedException();
            public ValueTask<string> GetBlobValueAsync(string language = null, int? version = null, CancellationToken cancellationToken = default)
                => new ValueTask<string>(blob);
        }

        [Fact]
        public void SnapshotDetachesAndNormalizesExternallyOwnedMaps()
        {
            var source = new FieldContainer
            {
                Shared = new Dictionary<string, string> { ["Title"] = "Original" },
                Unversioned = new Dictionary<string, Dictionary<string, string>>
                {
                    ["en"] = new Dictionary<string, string> { ["Summary"] = "Summary" }
                },
                Versioned = new Dictionary<string, Dictionary<string, Dictionary<string, string>>>
                {
                    ["en"] = new Dictionary<string, Dictionary<string, string>>
                    {
                        ["1"] = new Dictionary<string, string> { ["Text"] = "One" }
                    }
                }
            };
            var published = new Dictionary<string, string> { ["en"] = "1" };

            var snapshot = ItemFieldSnapshot.FromContainer(source, published);
            source.Shared["Title"] = "Changed";
            source.Unversioned["en"]["Summary"] = "Changed";
            source.Versioned["en"]["1"]["Text"] = "Changed";
            published["en"] = "2";

            Assert.Equal("Original", snapshot.GetShared("title"));
            Assert.Equal("Summary", snapshot.GetUnversioned("EN", "summary"));
            Assert.Equal("One", snapshot.GetVersioned("EN", "1", "text"));
            Assert.Equal("1", snapshot.PublishedVersions["EN"]);
        }

        [Fact]
        public void SnapshotViewsCannotBeMutatedThroughDictionaryInterfaces()
        {
            var snapshot = ItemFieldSnapshot.FromContainer(
                new FieldContainer()
                    .SetShared("Shared", "value")
                    .SetUnversioned("en", "Unversioned", "value")
                    .SetVersioned("en", 1, "Versioned", "value"));

            Assert.Throws<NotSupportedException>(() =>
                ((IDictionary<string, string>)snapshot.Shared).Add("Other", "value"));
            Assert.Throws<NotSupportedException>(() =>
                ((IDictionary<string, IReadOnlyDictionary<string, string>>)snapshot.Unversioned).Remove("en"));
            Assert.Throws<NotSupportedException>(() =>
                ((IDictionary<string, string>)snapshot.Unversioned["en"])["Unversioned"] = "changed");
            Assert.Throws<NotSupportedException>(() =>
                ((IDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>>)snapshot.Versioned).Clear());
            Assert.Throws<NotSupportedException>(() =>
                ((IDictionary<string, string>)snapshot.Versioned["en"]["1"])["Versioned"] = "changed");
        }

        [Fact]
        public void SnapshotProjectionBuildsIndependentSelectedContainers()
        {
            var snapshot = ItemFieldSnapshot.FromContainer(
                new FieldContainer()
                    .SetShared("Shared", "shared")
                    .SetUnversioned("en", "Summary", "summary")
                    .SetUnversioned("da", "Summary", "dansk")
                    .SetVersioned("en", 1, "Title", "one")
                    .SetVersioned("en", 2, "Title", "two")
                    .SetVersioned("da", 3, "Title", "tre"));
            var renameMap = new Dictionary<string, string> { ["Title"] = "Heading" };
            var projection = snapshot.Project()
                .ForLanguage("EN", (string[])null)
                .WithoutShared()
                .Latest()
                .RenameFields(renameMap)
                .MapField("Heading", value => value.ToUpperInvariant(), null, (string)null);
            renameMap["Title"] = "ChangedAfterConfiguration";

            var first = projection.Build();
            first.SetVersioned("en", 2, "Heading", "mutated");
            first.SetUnversioned("en", "Summary", "mutated");
            var second = projection.Build();

            Assert.Null(second.Shared);
            Assert.Single(second.Unversioned);
            Assert.Equal("summary", second.GetUnversioned("en", "Summary"));
            Assert.Equal("TWO", second.GetVersioned("en", 2, "Heading"));
            Assert.Null(second.GetVersioned("en", 1, "Heading"));
            Assert.Equal("two", snapshot.GetVersioned("en", 2, "Title"));
        }

        [Fact]
        public void SnapshotRejectsNullAndCaseAmbiguousExternalMaps()
        {
            var nullUnversioned = new FieldContainer
            {
                Unversioned = new Dictionary<string, Dictionary<string, string>> { ["en"] = null }
            };
            var caseAmbiguous = new FieldContainer
            {
                Shared = new Dictionary<string, string>
                {
                    ["Title"] = "one",
                    ["title"] = "two"
                }
            };

            Assert.Throws<InvalidOperationException>(() => ItemFieldSnapshot.FromContainer(nullUnversioned));
            Assert.Throws<InvalidOperationException>(() => ItemFieldSnapshot.FromContainer(caseAmbiguous));
        }

        [Fact]
        public void SnapshotDoesNotRetainAMutableFieldContainerGraph()
        {
            var retainedFieldTypes = typeof(ItemFieldSnapshot)
                .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .Select(field => field.FieldType)
                .ToList();

            Assert.DoesNotContain(typeof(FieldContainer), retainedFieldTypes);
        }

        private static ItemFieldSnapshot CreateMultilingualSnapshot()
        {
            return ItemFieldSnapshot.FromContainer(
                CreateMultilingualFields(),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["en"] = "2",
                    ["fr-CA"] = "5"
                });
        }

        private static FieldContainer CreateMultilingualFields()
        {
            return new FieldContainer()
                .SetShared("Shared", "shared")
                .SetUnversioned("en", "Language", "English")
                .SetUnversioned("fr-CA", "Language", "French")
                .SetUnversioned("da", "Language", "Danish")
                .SetVersioned("en", 1, "Title", "English 1")
                .SetVersioned("en", 2, "Title", "English 2")
                .SetVersioned("en", 3, "Title", "English 3")
                .SetVersioned("fr-CA", 2, "Title", "French 2")
                .SetVersioned("fr-CA", 5, "Title", "French 5")
                .SetVersioned("da", 4, "Title", "Danish 4");
        }

        private static void AssertNormalizedVersion(
            FieldContainer fields,
            string language,
            string targetVersion,
            string expectedTitle,
            string expectedSourceVersion)
        {
            Assert.True(fields.Versioned.TryGetValue(language, out var versions));
            var version = Assert.Single(versions);
            Assert.Equal(targetVersion, version.Key, ignoreCase: true);
            Assert.Equal(expectedTitle, version.Value["Title"]);
            Assert.Equal(language, version.Value["__SrcLang"]);
            Assert.Equal(expectedSourceVersion, version.Value["__SrcVer"]);
        }
    }
}
