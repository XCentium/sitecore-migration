using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Yaml.V3;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using V3YamlRepositoryProvider = Nevnet.Sitecore.Migration.Yaml.V3.YamlRepositoryProvider;

namespace Nevnet.Sitecore.Migration.Yaml.Tests.V3
{
    public sealed class YamlRepositoryProviderTests
    {
        private static readonly Guid ItemId = Guid.Parse("22222222-2222-2222-2222-222222222222");
        private static readonly Guid ListFieldId = Guid.Parse("11111111-1111-1111-1111-111111111111");
        private static readonly Guid BlobItemId = Guid.Parse("33333333-3333-3333-3333-333333333333");

        [Fact]
        public async Task OpenScansYamlFilesInDeterministicOrderAndIgnoresScindex()
        {
            using var corpus = Corpus.Create();
            corpus.Write("z-item.yml", ItemYaml());
            corpus.Write("nested/a-field.yaml", FieldDefinitionYaml());
            corpus.Write("ignored.scindex", "this is deliberately not YAML");

            var provider = new V3YamlRepositoryProvider();
            await using var first = await provider.OpenAsync(new RepositoryOpenRequest { Source = corpus.Root });
            await using var second = await provider.OpenAsync(new RepositoryOpenRequest { Source = corpus.Root });

            Assert.Equal(2, first.IndexRecords.Count);
            Assert.Equal(
                first.IndexRecords.Select(record => record.Locator.Value),
                second.IndexRecords.Select(record => record.Locator.Value));
            Assert.Equal(new[] { "nested/a-field.yaml", "z-item.yml" }, first.IndexRecords.Select(record => record.Locator.Value));
            Assert.All(first.IndexRecords, record => Assert.Equal("yaml-relative-file", record.Locator.Type));
        }

        [Fact]
        public async Task OpenIndexesAValidItemWithoutFieldSections()
        {
            using var corpus = Corpus.Create();
            corpus.Write("empty.yml", @"---
ID: ""66666666-6666-6666-6666-666666666666""
Parent: ""00000000-0000-0000-0000-000000000000""
Template: ""AAAAAAAA-1111-1111-1111-111111111111""
Path: /sitecore/content/Empty Item
");

            var provider = new V3YamlRepositoryProvider();
            await using var source = await provider.OpenAsync(new RepositoryOpenRequest { Source = corpus.Root });

            var record = Assert.Single(source.IndexRecords);
            Assert.Equal("Empty Item", record.Name);
        }

        [Fact]
        public async Task LoadFieldsNormalizesListValuesAndPreservesBlobSentinel()
        {
            using var corpus = Corpus.Create();
            corpus.Write("field.yml", FieldDefinitionYaml());
            corpus.Write("item.yml", ItemYaml());
            corpus.Write("blob.yml", BlobYaml());

            var provider = new V3YamlRepositoryProvider();
            await using var source = await provider.OpenAsync(new RepositoryOpenRequest { Source = corpus.Root });

            var itemRecord = source.IndexRecords.Single(record => record.Id == ItemId);
            var fields = await source.LoadFieldsAsync(itemRecord.Locator);
            Assert.Equal("{AAAAAAAA-AAAA-AAAA-AAAA-AAAAAAAAAAAA}|{BBBBBBBB-BBBB-BBBB-BBBB-BBBBBBBBBBBB}", fields.GetShared("Related Items"));

            var blobRecord = source.IndexRecords.Single(record => record.Id == BlobItemId);
            var blobFields = await source.LoadFieldsAsync(blobRecord.Locator);
            Assert.Equal(FieldContainer.BlobSentinel, blobFields.GetVersioned("en", 1, "Blob"));
            Assert.Equal("SGVsbG8=", await source.LoadBlobValueAsync(blobRecord.Locator, "en", 1));
        }

        [Fact]
        public async Task ConcurrentFieldAndBlobReadsReturnEquivalentValues()
        {
            using var corpus = Corpus.Create();
            corpus.Write("field.yml", FieldDefinitionYaml());
            corpus.Write("item.yml", ItemYaml());
            corpus.Write("blob.yml", BlobYaml());

            var provider = new V3YamlRepositoryProvider(new YamlProviderOptions { MaxConcurrentReads = 2 });
            await using var source = await provider.OpenAsync(new RepositoryOpenRequest { Source = corpus.Root });
            var item = source.IndexRecords.Single(record => record.Id == ItemId);
            var blob = source.IndexRecords.Single(record => record.Id == BlobItemId);

            var fieldReads = Enumerable.Range(0, 20)
                .Select(async _ => (await source.LoadFieldsAsync(item.Locator)).GetShared("Related Items"));
            var blobReads = Enumerable.Range(0, 20)
                .Select(_ => source.LoadBlobValueAsync(blob.Locator, "en", 1).AsTask());
            var fieldValues = await Task.WhenAll(fieldReads);
            var blobValues = await Task.WhenAll(blobReads);

            Assert.Equal(20, fieldValues.Length);
            Assert.Equal(20, blobValues.Length);
            Assert.All(fieldValues, value => Assert.Contains("|", value));
            Assert.All(blobValues, value => Assert.Equal("SGVsbG8=", value));
        }

        [Fact]
        public async Task MalformedHeaderStopsRepositoryOpen()
        {
            using var corpus = Corpus.Create();
            corpus.Write("bad.yml", @"---
ID: not-a-guid
Parent: ""00000000-0000-0000-0000-000000000000""
Template: ""AAAAAAAA-1111-1111-1111-111111111111""
Path: /sitecore/content/Bad
");

            var provider = new V3YamlRepositoryProvider();
            var exception = await Assert.ThrowsAsync<RepositoryFormatException>(
                () => provider.OpenAsync(new RepositoryOpenRequest { Source = corpus.Root }));

            Assert.Contains("ID", exception.Message);
            Assert.Contains("bad.yml", exception.Message);
        }

        [Fact]
        public async Task MalformedFieldDataFailsHydrationWithoutPreventingLaterReads()
        {
            using var corpus = Corpus.Create();
            corpus.Write("field.yml", FieldDefinitionYaml());
            corpus.Write("good.yml", ItemYaml());
            corpus.Write("bad.yml", MalformedFieldYaml());

            var provider = new V3YamlRepositoryProvider();
            await using var source = await provider.OpenAsync(new RepositoryOpenRequest { Source = corpus.Root });
            var bad = source.IndexRecords.Single(record => record.Path.EndsWith("/Bad Fields", StringComparison.Ordinal));
            var good = source.IndexRecords.Single(record => record.Id == ItemId);

            var exception = await Assert.ThrowsAsync<RepositoryFormatException>(
                () => source.LoadFieldsAsync(bad.Locator).AsTask());
            Assert.Contains("field definition ID", exception.Message);

            var later = await source.LoadFieldsAsync(good.Locator);
            Assert.Contains("|", later.GetShared("Related Items"));
        }

        [Fact]
        public async Task PersistedIndexMustMatchProviderAndMissingFilesFailWhenRead()
        {
            using var corpus = Corpus.Create();
            corpus.Write("item.yml", ItemYaml());
            var provider = new V3YamlRepositoryProvider();
            await using var scanned = await provider.OpenAsync(new RepositoryOpenRequest { Source = corpus.Root });

            var wrongProvider = new RepositoryIndexSnapshot
            {
                ProviderName = "other",
                ProviderFormatVersion = "1",
                CorpusIdentity = Path.GetFullPath(corpus.Root),
                Records = scanned.IndexRecords
            };
            await Assert.ThrowsAsync<RepositoryFormatException>(
                () => provider.OpenAsync(new RepositoryOpenRequest
                {
                    Source = corpus.Root,
                    PersistedIndex = wrongProvider
                }));

            var valid = new RepositoryIndexSnapshot
            {
                ProviderName = "yaml",
                ProviderFormatVersion = "1",
                CorpusIdentity = Path.GetFullPath(corpus.Root),
                Records = scanned.IndexRecords
            };
            File.Delete(Path.Combine(corpus.Root, "item.yml"));
            await using var persisted = await provider.OpenAsync(new RepositoryOpenRequest
            {
                Source = corpus.Root,
                PersistedIndex = valid
            });
            var missing = await Assert.ThrowsAsync<RepositoryFormatException>(
                () => persisted.LoadFieldsAsync(persisted.IndexRecords.Single().Locator).AsTask());
            Assert.Contains("field hydration failed", missing.Message);
        }

        [Fact]
        public async Task HydrationPrecomputesPublishedVersionWithoutAQueryContext()
        {
            using var corpus = Corpus.Create();
            corpus.Write("field.yml", FieldDefinitionYaml());
            corpus.Write("final-state.yml", WorkflowStateYaml("77777777-7777-7777-7777-777777777777", true));
            corpus.Write("draft-state.yml", WorkflowStateYaml("88888888-8888-8888-8888-888888888888", false));
            corpus.Write("versioned.yml", VersionedWorkflowItemYaml());

            var provider = new V3YamlRepositoryProvider();
            await using var source = await provider.OpenAsync(new RepositoryOpenRequest { Source = corpus.Root });
            var record = source.IndexRecords.Single(item => item.Path == "/sitecore/content/Workflow Item");

            var fields = await source.LoadFieldsAsync(record.Locator);
            var projected = fields.Project().Published().NormalizeToPublished().Build();

            Assert.Equal("Final", projected.GetVersioned("en", FieldContainer.PublishedVersionKey, "Title"));
        }

        private static string FieldDefinitionYaml()
        {
            return @"---
ID: ""11111111-1111-1111-1111-111111111111""
Parent: ""00000000-0000-0000-0000-000000000000""
Template: ""455A3E98-A627-4B40-8035-E683A0331AC7""
Path: /sitecore/templates/Project/Related Items
SharedFields:
- ID: ""AB162CC0-DC80-4ABF-8871-998EE5D7BA32""
  Hint: Type
  Value: TreelistEx
";
        }

        private static string ItemYaml()
        {
            return @"---
ID: ""22222222-2222-2222-2222-222222222222""
Parent: ""00000000-0000-0000-0000-000000000000""
Template: ""AAAAAAAA-1111-1111-1111-111111111111""
Path: /sitecore/content/List Item
SharedFields:
- ID: ""11111111-1111-1111-1111-111111111111""
  Hint: Related Items
  Value: |
    {AAAAAAAA-AAAA-AAAA-AAAA-AAAAAAAAAAAA}
    {BBBBBBBB-BBBB-BBBB-BBBB-BBBBBBBBBBBB}
";
        }

        private static string BlobYaml()
        {
            return @"---
ID: ""33333333-3333-3333-3333-333333333333""
Parent: ""00000000-0000-0000-0000-000000000000""
Template: ""AAAAAAAA-1111-1111-1111-111111111111""
Path: /sitecore/media library/Blob Item
Languages:
- Language: en
  Versions:
  - Version: 1
    Fields:
    - ID: ""44444444-4444-4444-4444-444444444444""
      Hint: Blob
      Value: |
        SGVsbG8=
";
        }

        private static string MalformedFieldYaml()
        {
            return @"---
ID: ""55555555-5555-5555-5555-555555555555""
Parent: ""00000000-0000-0000-0000-000000000000""
Template: ""AAAAAAAA-1111-1111-1111-111111111111""
Path: /sitecore/content/Bad Fields
SharedFields:
- Hint: Missing ID
  Value: value
";
        }

        private static string WorkflowStateYaml(string id, bool final)
        {
            return $@"---
ID: ""{id}""
Parent: ""00000000-0000-0000-0000-000000000000""
Template: ""AAAAAAAA-1111-1111-1111-111111111111""
Path: /sitecore/system/Workflows/State-{id}
SharedFields:
- ID: ""{ListFieldId:B}""
  Hint: Final
  Value: {(final ? "1" : "0")}
";
        }

        private static string VersionedWorkflowItemYaml()
        {
            return $@"---
ID: ""99999999-9999-9999-9999-999999999999""
Parent: ""00000000-0000-0000-0000-000000000000""
Template: ""AAAAAAAA-1111-1111-1111-111111111111""
Path: /sitecore/content/Workflow Item
Languages:
- Language: en
  Versions:
  - Version: 1
    Fields:
    - ID: ""{ListFieldId:B}""
      Hint: __Workflow state
      Value: ""{{88888888-8888-8888-8888-888888888888}}""
    - ID: ""{ListFieldId:B}""
      Hint: Title
      Value: Draft
  - Version: 2
    Fields:
    - ID: ""{ListFieldId:B}""
      Hint: __Workflow state
      Value: ""{{77777777-7777-7777-7777-777777777777}}""
    - ID: ""{ListFieldId:B}""
      Hint: Title
      Value: Final
";
        }

        private sealed class Corpus : IDisposable
        {
            private Corpus(string root)
            {
                Root = root;
            }

            public string Root { get; }

            public static Corpus Create()
            {
                var root = Path.Combine(Path.GetTempPath(), "migration-yaml-v3-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(root);
                return new Corpus(root);
            }

            public void Write(string relativePath, string contents)
            {
                var path = Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, contents);
            }

            public void Dispose()
            {
                if (Directory.Exists(Root))
                    Directory.Delete(Root, recursive: true);
            }
        }
    }
}
