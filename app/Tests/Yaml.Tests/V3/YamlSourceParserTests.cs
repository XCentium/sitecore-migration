using Nevnet.Sitecore.Migration.Yaml.Source;
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Nevnet.Sitecore.Migration.Yaml.Tests.V3
{
    public sealed class YamlSourceParserTests
    {
        [Theory]
        [InlineData("\n", false)]
        [InlineData("\r\n", true)]
        public async Task ParsesBomAndEitherNewlineStyle(string newline, bool emitBom)
        {
            using var file = TemporaryYaml.Create(ValidItem(newline), emitBom);

            var item = await new YamlSourceParser().ParseAsync(file.Path);

            Assert.Equal(Guid.Parse("11111111-1111-1111-1111-111111111111"), item.Id);
            Assert.Equal("Item", item.Name);
            Assert.Equal("Title", Assert.Single(item.SharedFields).Hint);
        }

        [Fact]
        public async Task IgnoresUnknownPropertiesAndNestedTopLevelSections()
        {
            var yaml = Header() + @"FutureSection:
  FutureProperty: value
  FutureList:
  - One: two
SharedFields:
- FutureFieldMetadata:
    Nested: value
  ID: ""44444444-4444-4444-4444-444444444444""
  Hint: Title
  Value: Hello
Languages:
- FutureLanguageMetadata: value
  Language: en
  Versions:
  - FutureVersionMetadata: value
    Version: 1
    Fields:
    - ID: ""55555555-5555-5555-5555-555555555555""
      FutureProperty: value
      Hint: Text
      Value: World
";
            using var file = TemporaryYaml.Create(yaml);

            var item = await new YamlSourceParser().ParseAsync(file.Path);

            Assert.Equal("Hello", Assert.Single(item.SharedFields).Value);
            Assert.Equal("World", Assert.Single(Assert.Single(item.Languages).Versions).Fields[0].Value);
        }

        [Fact]
        public async Task InvalidGuidReportsFileAndExactLine()
        {
            using var file = TemporaryYaml.Create(@"---
ID: not-a-guid
Parent: ""00000000-0000-0000-0000-000000000000""
Template: ""33333333-3333-3333-3333-333333333333""
Path: /sitecore/content/Item
");

            var exception = await Assert.ThrowsAsync<FormatException>(
                () => new YamlSourceParser().ParseHeaderAsync(file.Path));

            Assert.Contains(file.Path, exception.Message);
            Assert.Contains("line 2", exception.Message);
            Assert.Contains("valid GUID", exception.Message);
        }

        [Fact]
        public async Task DuplicateKnownPropertyReportsItsLine()
        {
            var yaml = Header() + @"SharedFields:
- ID: ""44444444-4444-4444-4444-444444444444""
  Hint: Title
  Hint: Duplicate
  Value: Hello
";
            using var file = TemporaryYaml.Create(yaml);

            var exception = await Assert.ThrowsAsync<FormatException>(
                () => new YamlSourceParser().ParseAsync(file.Path));

            Assert.Contains(file.Path, exception.Message);
            Assert.Contains("line 9", exception.Message);
            Assert.Contains("appears more than once", exception.Message);
        }

        [Fact]
        public async Task IllegalIndentationReportsItsLine()
        {
            var yaml = Header() + @"Languages:
- Language: en
   Versions:
  - Version: 1
";
            using var file = TemporaryYaml.Create(yaml);

            var exception = await Assert.ThrowsAsync<FormatException>(
                () => new YamlSourceParser().ParseAsync(file.Path));

            Assert.Contains("line 8", exception.Message);
            Assert.Contains("indented exactly 2 spaces", exception.Message);
        }

        [Theory]
        [MemberData(nameof(IncompleteRecordCases))]
        public async Task RejectsIncompleteKnownRecords(string body, string expectedMessage)
        {
            using var file = TemporaryYaml.Create(Header() + body);

            var exception = await Assert.ThrowsAsync<FormatException>(
                () => new YamlSourceParser().ParseAsync(file.Path));

            Assert.Contains(file.Path, exception.Message);
            Assert.Contains("line", exception.Message);
            Assert.Contains(expectedMessage, exception.Message);
        }

        [Fact]
        public async Task BlobValuesAreSkippedUnlessExplicitlyRequested()
        {
            var yaml = Header() + @"Languages:
- Language: en
  Versions:
  - Version: 1
    Fields:
    - ID: ""55555555-5555-5555-5555-555555555555""
      Hint: Blob
      Value: |
        SGVsbG8=
";
            using var file = TemporaryYaml.Create(yaml);
            var parser = new YamlSourceParser();

            var skipped = await parser.ParseAsync(file.Path);
            var included = await parser.ParseAsync(file.Path, includeBlobValues: true);

            Assert.Null(skipped.Languages[0].Versions[0].Fields[0].Value);
            Assert.Equal("SGVsbG8=", included.Languages[0].Versions[0].Fields[0].Value);
            Assert.Equal("SGVsbG8=", await parser.ParseBlobValueAsync(file.Path, "en", "1"));
        }

        [Fact]
        public async Task TabsInsideBlockScalarContentArePreserved()
        {
            var yaml = Header() + "SharedFields:\n" +
                "- ID: \"44444444-4444-4444-4444-444444444444\"\n" +
                "  Hint: Text\n" +
                "  Value: |\n" +
                "    before\n" +
                "    \tinside\n";
            using var file = TemporaryYaml.Create(yaml);

            var item = await new YamlSourceParser().ParseAsync(file.Path);

            Assert.Contains("\tinside", Assert.Single(item.SharedFields).Value);
        }

        [Fact]
        public async Task QuotedScalarRemovesOnlyOuterQuotesAndPreservesBackslashes()
        {
            var yaml = Header() + @"SharedFields:
- ID: ""44444444-4444-4444-4444-444444444444""
  Hint: Text
  Value: ""C:\content\literal\ntext""
";
            using var file = TemporaryYaml.Create(yaml);

            var item = await new YamlSourceParser().ParseAsync(file.Path);

            Assert.Equal(@"C:\content\literal\ntext", Assert.Single(item.SharedFields).Value);
        }

        [Theory]
        [InlineData("|-")]
        [InlineData("|+")]
        [InlineData(">")]
        [InlineData(">-")]
        [InlineData(">+")]
        public async Task RejectsUnsupportedBlockScalarIndicators(string indicator)
        {
            var yaml = Header() + "SharedFields:\n" +
                "- ID: \"44444444-4444-4444-4444-444444444444\"\n" +
                "  Hint: Text\n" +
                "  Value: " + indicator + "\n" +
                "    content\n";
            using var file = TemporaryYaml.Create(yaml);

            var exception = await Assert.ThrowsAsync<FormatException>(
                () => new YamlSourceParser().ParseAsync(file.Path));

            Assert.Contains("not supported", exception.Message);
            Assert.Contains("line 9", exception.Message);
        }

        [Fact]
        public async Task ObservesCancellationBeforeReading()
        {
            using var file = TemporaryYaml.Create(ValidItem("\n"));
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => new YamlSourceParser().ParseAsync(file.Path, cancellationToken: cancellation.Token));
        }

        public static object[][] IncompleteRecordCases => new[]
        {
            new object[]
            {
                @"SharedFields:
- ID: ""44444444-4444-4444-4444-444444444444""
  Hint: Title
",
                "required 'Value'"
            },
            new object[]
            {
                @"Languages:
- FutureProperty: value
  Versions:
  - Version: 1
",
                "required 'Language'"
            },
            new object[]
            {
                @"Languages:
- Language: en
  Versions:
  - FutureProperty: value
    Fields:
",
                "required 'Version'"
            },
            new object[]
            {
                @"Languages:
- Language: en
  Versions:
  - Version: zero
",
                "positive integer"
            }
        };

        private static string Header()
        {
            return @"---
ID: ""11111111-1111-1111-1111-111111111111""
Parent: ""22222222-2222-2222-2222-222222222222""
Template: ""33333333-3333-3333-3333-333333333333""
Path: /sitecore/content/Item
";
        }

        private static string ValidItem(string newline)
        {
            return Header().Replace("\r\n", "\n").Replace("\n", newline) +
                string.Join(newline, new[]
                {
                    "SharedFields:",
                    "- ID: \"44444444-4444-4444-4444-444444444444\"",
                    "  Hint: Title",
                    "  Value: Hello",
                    string.Empty
                });
        }

        private sealed class TemporaryYaml : IDisposable
        {
            private TemporaryYaml(string path)
            {
                Path = path;
            }

            public string Path { get; }

            public static TemporaryYaml Create(string contents, bool emitBom = false)
            {
                var path = System.IO.Path.Combine(
                    System.IO.Path.GetTempPath(),
                    "migration-parser-" + Guid.NewGuid().ToString("N") + ".yml");
                File.WriteAllText(path, contents, new UTF8Encoding(emitBom));
                return new TemporaryYaml(path);
            }

            public void Dispose()
            {
                if (File.Exists(Path))
                    File.Delete(Path);
            }
        }
    }
}
