using Nevnet.Sitecore.Migration.Runtime.V3.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace Nevnet.Sitecore.Migration.Runtime.Tests.Instructions
{
    public sealed class FieldProjectionNdjsonTests
    {
        [Fact]
        public async Task LatestProjectionNormalizedToFirstWritesExpectedMultilingualFields()
        {
            var fields = CreateMultilingualSnapshot()
                .Project()
                .Latest()
                .NormalizeToFirst()
                .Build();

            var serialized = await WriteAndReadFieldsAsync(fields);

            AssertSerializedVersion(serialized, "en", FieldContainer.FirstVersionKey, "English 3", "3");
            AssertSerializedVersion(serialized, "fr-CA", FieldContainer.FirstVersionKey, "French 5", "5");
            AssertSerializedVersion(serialized, "da", FieldContainer.FirstVersionKey, "Danish 4", "4");
            Assert.Equal("shared", serialized.GetProperty("Shared").GetProperty("Shared").GetString());
        }

        [Fact]
        public async Task FirstProjectionNormalizedToLatestWritesExpectedMultilingualFields()
        {
            var fields = CreateMultilingualSnapshot()
                .Project()
                .First()
                .NormalizeToLatest()
                .Build();

            var serialized = await WriteAndReadFieldsAsync(fields);

            AssertSerializedVersion(serialized, "en", FieldContainer.LatestVersionKey, "English 1", "1");
            AssertSerializedVersion(serialized, "fr-CA", FieldContainer.LatestVersionKey, "French 2", "2");
            AssertSerializedVersion(serialized, "da", FieldContainer.LatestVersionKey, "Danish 4", "4");
        }

        [Fact]
        public async Task PublishedProjectionWritesOnlyPublishedVersionedValues()
        {
            var fields = CreateMultilingualSnapshot()
                .Project()
                .Published()
                .NormalizeToPublished()
                .Build();

            var serialized = await WriteAndReadFieldsAsync(fields);

            AssertSerializedVersion(serialized, "en", FieldContainer.PublishedVersionKey, "English 2", "2");
            AssertSerializedVersion(serialized, "fr-CA", FieldContainer.PublishedVersionKey, "French 5", "5");
            Assert.False(serialized.GetProperty("Versioned").TryGetProperty("da", out _));
            Assert.Equal(
                "Danish",
                serialized.GetProperty("Unversioned").GetProperty("da").GetProperty("Language").GetString());
        }

        [Theory]
        [InlineData(FieldContainer.FirstVersionKey)]
        [InlineData(FieldContainer.LatestVersionKey)]
        public async Task PublishedProjectionWritesPublishedSourcesToRequestedWireTarget(string targetVersion)
        {
            var projection = CreateMultilingualSnapshot().Project().Published();
            var fields = string.Equals(targetVersion, FieldContainer.FirstVersionKey, StringComparison.Ordinal)
                ? projection.NormalizeToFirst().Build()
                : projection.NormalizeToLatest().Build();

            var serialized = await WriteAndReadFieldsAsync(fields);

            AssertSerializedVersion(serialized, "en", targetVersion, "English 2", "2");
            AssertSerializedVersion(serialized, "fr-CA", targetVersion, "French 5", "5");
            Assert.False(serialized.GetProperty("Versioned").TryGetProperty("da", out _));
        }

        [Fact]
        public async Task PublishedProjectionOmitsInvalidAndMissingPublishedVersionsFromNdjson()
        {
            var snapshot = ItemFieldSnapshot.FromContainer(
                CreateMultilingualFields(),
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    ["en"] = "99",
                    ["fr-CA"] = "5"
                });
            var fields = snapshot.Project().Published().NormalizeToPublished().Build();

            var serialized = await WriteAndReadFieldsAsync(fields);
            var versioned = serialized.GetProperty("Versioned");

            Assert.False(versioned.TryGetProperty("en", out _));
            AssertSerializedVersion(serialized, "fr-CA", FieldContainer.PublishedVersionKey, "French 5", "5");
            Assert.False(versioned.TryGetProperty("da", out _));
        }

        [Fact]
        public async Task PublishedProjectionWritesOnlyExplicitlySelectedLanguages()
        {
            var fields = CreateMultilingualSnapshot()
                .Project()
                .ForLanguages("en")
                .Published()
                .NormalizeToPublished()
                .Build();

            var serialized = await WriteAndReadFieldsAsync(fields);

            AssertSerializedVersion(serialized, "en", FieldContainer.PublishedVersionKey, "English 2", "2");
            Assert.Single(serialized.GetProperty("Versioned").EnumerateObject());
            Assert.Single(serialized.GetProperty("Unversioned").EnumerateObject());
            Assert.Equal(
                "English",
                serialized.GetProperty("Unversioned").GetProperty("en").GetProperty("Language").GetString());
        }

        private static async Task<JsonElement> WriteAndReadFieldsAsync(FieldContainer fields)
        {
            var folder = Path.Combine(
                Path.GetTempPath(),
                "migration-field-projection-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);

            try
            {
                await using var output = new InstructionOutputEntry(folder, "projection");
                output.Instructions.Add(new UpdateFieldsInstruction
                {
                    ItemId = "{11111111-1111-1111-1111-111111111111}",
                    Fields = fields
                });

                var report = await output.SealAndPublishAsync();
                var line = Assert.Single(File.ReadAllLines(Assert.Single(report.Files).Path));
                using var document = JsonDocument.Parse(line);
                Assert.Equal("UpdateFields", document.RootElement.GetProperty("Action").GetString());
                return document.RootElement.GetProperty("Fields").Clone();
            }
            finally
            {
                try
                {
                    Directory.Delete(folder, recursive: true);
                }
                catch
                {
                }
            }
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

        private static void AssertSerializedVersion(
            JsonElement fields,
            string language,
            string targetVersion,
            string expectedTitle,
            string expectedSourceVersion)
        {
            var languageVersions = fields.GetProperty("Versioned").GetProperty(language);
            var version = Assert.Single(languageVersions.EnumerateObject());
            Assert.Equal(targetVersion, version.Name, ignoreCase: true);
            Assert.Equal(expectedTitle, version.Value.GetProperty("Title").GetString());
            Assert.Equal(language, version.Value.GetProperty("__SrcLang").GetString());
            Assert.Equal(expectedSourceVersion, version.Value.GetProperty("__SrcVer").GetString());
        }
    }
}
