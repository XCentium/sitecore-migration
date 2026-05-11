using System;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class ItemFieldSnapshotTests
    {
        [Fact]
        public void ProjectBuildReturnsDetachedMutableContainer()
        {
            var snapshot = ItemFieldSnapshot.FromContainer(
                new FieldContainer()
                    .SetShared("Title", "Original"));

            var projected = snapshot.Project().Latest().Build();
            projected.SetShared("Title", "Changed");
            projected.SetShared("NewField", "Value");

            Assert.Equal("Original", snapshot.GetShared("Title"));
            Assert.Equal("Changed", projected.GetShared("Title"));
            Assert.False(snapshot.TryGetShared("NewField", out _));
        }

        [Fact]
        public void ProjectLatestNormalizeToLatestBuildsDetachedMultiLanguageContainer()
        {
            var snapshot = ItemFieldSnapshot.FromContainer(
                new FieldContainer()
                    .SetShared("Title", "Shared Title")
                    .SetUnversioned("en", "Summary", "English summary")
                    .SetUnversioned("fr", "Summary", "French summary")
                    .SetVersioned("en", 1, "Body", "English body v1")
                    .SetVersioned("en", 3, "Body", "English body v3")
                    .SetVersioned("fr", 2, "Body", "French body v2")
                    .SetVersioned("fr", 5, "Body", "French body v5"));

            var projected = snapshot.Project()
                .ForLanguages("en", "fr")
                .Latest()
                .NormalizeToLatest()
                .Build();

            Assert.Equal("Shared Title", projected.GetShared("Title"));
            Assert.Equal("English summary", projected.GetUnversioned("en", "Summary"));
            Assert.Equal("French summary", projected.GetUnversioned("fr", "Summary"));
            Assert.Equal(snapshot.GetVersioned("en", 3, "Body"), projected.GetVersioned("en", "Latest", "Body"));
            Assert.Equal("3", projected.GetVersioned("en", "Latest", "__SrcVer"));
            Assert.Equal(snapshot.GetVersioned("fr", 5, "Body"), projected.GetVersioned("fr", "Latest", "Body"));
            Assert.Equal("5", projected.GetVersioned("fr", "Latest", "__SrcVer"));
            Assert.False(snapshot.TryGetVersioned("en", "Latest", "Body", out _));
        }

        [Fact]
        public void ProjectLatestNormalizeToVersionRetargetsTheLatestVersion()
        {
            var container = new FieldContainer()
                .SetShared("Title", "Shared Title")
                .SetVersioned("en", 1, "Title", "English v1")
                .SetVersioned("en", 4, "Title", "English v4")
                .SetVersioned("fr", 2, "Title", "French v2");

            var projected = container.Project()
                .ForLanguages("en", "fr")
                .Latest()
                .NormalizeToVersion(7, exactMatchOnly: true, keepPaddedVersions: true)
                .Build();

            Assert.Equal("Shared Title", projected.GetShared("Title"));
            Assert.Equal("English v4", projected.GetVersioned("en", "7", "Title"));
            Assert.Equal("4", projected.GetVersioned("en", "7", "__SrcVer"));
            Assert.Equal("true", projected.GetVersioned("en", "7", "__TargetExactMatchOnly"));
            Assert.Equal("true", projected.GetVersioned("en", "7", "__KeepPaddedVersions"));
            Assert.Equal("French v2", projected.GetVersioned("fr", "7", "Title"));
            Assert.Equal("2", projected.GetVersioned("fr", "7", "__SrcVer"));
            Assert.Equal("true", projected.GetVersioned("fr", "7", "__TargetExactMatchOnly"));
            Assert.Equal("true", projected.GetVersioned("fr", "7", "__KeepPaddedVersions"));
        }

        [Fact]
        public void ProjectLatestNormalizeToFirstRetargetsTheLatestVersion()
        {
            var container = new FieldContainer()
                .SetVersioned("en", 1, "Title", "English v1")
                .SetVersioned("en", 4, "Title", "English v4")
                .SetVersioned("fr", 2, "Title", "French v2")
                .SetVersioned("fr", 9, "Title", "French v9");

            var projected = container.Project()
                .ForLanguages("en", "fr")
                .Latest()
                .NormalizeToFirst()
                .Build();

            Assert.Equal("English v4", projected.GetVersioned("en", "First", "Title"));
            Assert.Equal("4", projected.GetVersioned("en", "First", "__SrcVer"));
            Assert.Equal("French v9", projected.GetVersioned("fr", "First", "Title"));
            Assert.Equal("9", projected.GetVersioned("fr", "First", "__SrcVer"));
        }

        [Fact]
        public void ProjectPublishedSelectsFinalVersionAndCanNormalizeToPublished()
        {
            var publishedState = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
            var sourceRepository = new FakeItemRepository("source")
                .MarkFinalState(publishedState)
                .AddItem(
                    new ItemData(
                        Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
                        Guid.Empty,
                        Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
                        "Home",
                        "/sitecore/content/Home",
                        "/sitecore/content/Home.yml"));

            var context = new TestPathContext();
            context.SourceItem = ResolvedItem.FromSourceData(
                sourceRepository,
                context,
                sourceRepository.GetById(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")));

            var projected = new FieldContainer()
                .SetVersioned("en", 1, "__Workflow state", Guid.NewGuid().ToString("B"))
                .SetVersioned("en", 1, "Title", "Draft")
                .SetVersioned("en", 2, "__Workflow state", publishedState.ToString("B"))
                .SetVersioned("en", 2, "Title", "Published")
                .Project()
                .Published(context)
                .NormalizeToPublished()
                .Build();

            Assert.Equal("Published", projected.GetVersioned("en", "Published", "Title"));
            Assert.Equal("2", projected.GetVersioned("en", "Published", "__SrcVer"));
        }

        [Fact]
        public void ProjectRenameMapAndResetApplyToSelectedVersionsOnly()
        {
            var container = new FieldContainer()
                .SetShared("SharedTitle", "Shared Title")
                .SetVersioned("en", 1, "Title", "English v1")
                .SetVersioned("en", 2, "Title", "English v2")
                .SetVersioned("en", 2, "Subtitle", "Keep this")
                .SetVersioned("fr", 1, "Title", "French v1");

            var projected = container.Project()
                .WithoutShared()
                .ForLanguage("en", (string[])null)
                .Latest()
                .NormalizeToLatest()
                .RenameField("Title", "Heading")
                .MapField("Heading", value => value.ToUpperInvariant(), version: (int?)null)
                .ResetField("Subtitle", version: (int?)null)
                .Build();

            Assert.False(projected.TryGetShared("SharedTitle", out _));
            Assert.Equal("ENGLISH V2", projected.GetVersioned("en", "Latest", "Heading"));
            Assert.Equal(FieldContainer.ResetValue, projected.GetVersioned("en", "Latest", "Subtitle"));
            Assert.False(projected.TryGetVersioned("fr", "Latest", "Heading", out _));
        }

        [Fact]
        public void ProjectSelectionHelpersFilterAndRetainExpectedVersions()
        {
            var snapshot = ItemFieldSnapshot.FromContainer(
                new FieldContainer()
                    .SetShared("Shared", "Keep")
                    .SetVersioned("en", 1, "Title", "en1")
                    .SetVersioned("en", 2, "Title", "en2")
                    .SetVersioned("fr", 1, "Title", "fr1")
                    .SetFirstVersion("en", "Title", "en-first"));

            var withShared = snapshot.Project().WithShared().Latest().Build();
            var withoutShared = snapshot.Project().WithoutShared().Latest().Build();
            var versionTwo = snapshot.Project().ForVersion(2).Latest().Build();
            var versions = snapshot.Project().ForVersions("1", "2").First().Build();
            var first = snapshot.Project().ForVersions("1", "2").First().Build();
            var firstVersion = snapshot.Project().ForFirstVersion("en").First().Build();

            Assert.Equal("Keep", withShared.GetShared("Shared"));
            Assert.False(withoutShared.TryGetShared("Shared", out _));
            Assert.Equal("en2", versionTwo.GetVersioned("en", 2, "Title"));
            Assert.False(versionTwo.TryGetVersioned("en", 1, "Title", out _));
            Assert.Equal("en1", versions.GetVersioned("en", 1, "Title"));
            Assert.Equal("fr1", versions.GetVersioned("fr", 1, "Title"));
            Assert.Equal("en1", first.GetVersioned("en", 1, "Title"));
            Assert.Equal("fr1", first.GetVersioned("fr", 1, "Title"));
            Assert.Equal("en-first", firstVersion.GetVersioned("en", FieldContainer.FirstVersionKey, "Title"));
        }

        [Fact]
        public void PublishedSelectionWithoutContextThrows()
        {
            var snapshot = ItemFieldSnapshot.FromContainer(
                new FieldContainer()
                    .SetVersioned("en", 1, "__Workflow state", "{aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa}")
                    .SetVersioned("en", 1, "Title", "Draft"));

            Assert.Throws<InvalidOperationException>(() => snapshot.Project().Published(null).NormalizeToPublished().Build());
        }
    }
}
