using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.Yaml;
using Nevnet.Sitecore.Migration.Yaml.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.YamlCorpusTests
{
    public sealed class YamlCorpusTests
    {
        [Fact]
        public void ImageCard1FixtureContainsSharedAndFinalRenderings()
        {
            var text = File.ReadAllText(FixtureFile("Image Card 1.yml"));

            Assert.Contains("Hint: __Renderings", text);
            Assert.Contains("Hint: __Final Renderings", text);
            Assert.Contains("195C2315-9EB8-42CC-B76A-B65FAE7494F8", text);
            Assert.Contains("CF24393A-D051-439E-A6D1-6B17F5DC7098", text);
            Assert.Contains("section-content", text);
            Assert.Contains("Text Card 1", text);
        }

        [Fact]
        public void PageFixtureContainsOnlyFinalRenderings()
        {
            var text = File.ReadAllText(FixtureFile("Page.yml"));

            Assert.DoesNotContain("Hint: __Renderings", text);
            Assert.Contains("Hint: __Final Renderings", text);
            Assert.Contains("BEE7C32A-C356-42F9-B5AE-15396832CC3F", text);
            Assert.Contains("AB260D5C-CEE7-433E-843F-DBDEFC9296F3", text);
            Assert.Contains("page:/Data/Hero", text);
            Assert.Contains("Clear on publish", text);
        }

        [Fact]
        public void TrainerBiosFixtureContainsMultipleFinalRenderings()
        {
            var text = File.ReadAllText(FixtureFile("Trainer Bios.yml"));

            Assert.Contains("Hint: __Final Renderings", text);
            Assert.Contains("9EF50A76-74AC-4CB7-9BB2-0AA07213CBC8", text);
            Assert.Contains("D50D3367-8B59-4EA1-950E-E15DB22333BF", text);
            Assert.Contains("rls", text);
            Assert.Contains("Hero Theme", text);
        }

        [Fact]
        public void MediaFixtureIsRepresentedInTheLocalCorpus()
        {
            var text = File.ReadAllText(FixtureFile("mytest.yml"));

            Assert.Contains("/sitecore/media library/mytest", text);
            Assert.Contains("fe5dd826-48c6-436d-b87a-7c4210c7413b", text);
            Assert.Contains("Hint: __Workflow", text);
        }

        [Fact]
        public async Task TreeListFixtureNormalizesLineBreaksToPipes()
        {
            var fixtureText = File.ReadAllText(FixtureFile("Base template.yml"));
            var seededFieldIds = fixtureText
                .Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(line => line.Trim())
                .Where(line => line.IndexOf("ID:", StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(line =>
                {
                    var index = line.IndexOf("ID:", StringComparison.OrdinalIgnoreCase);
                    return line.Substring(index + 3).Trim().Trim('"');
                })
                .Select(value => Guid.Parse(value))
                .ToArray();

            var settings = new FieldNormalizationSettings(new[] { "tree list" }, seededFieldIds);
            var repository = await YamlRepository.CreateAsync(FixtureRoot(), settings);
            var fields = await repository.GetFieldsAsync(
                Guid.Parse("12c33f3f-86c5-43a5-aeb4-5598cec45116"),
                new StubPathContext());

            Assert.Equal("{60D73634-20C1-46B6-B654-897C5EC26ED3}|{2C3C7DA6-57E7-4612-8C52-80E368906256}", fields.GetShared("Validate Button"));
            Assert.Equal("{60D73634-20C1-46B6-B654-897C5EC26ED3}|{2C3C7DA6-57E7-4612-8C52-80E368906256}", fields.GetShared("Quick Action Bar"));
            Assert.Equal("{60D73634-20C1-46B6-B654-897C5EC26ED3}|{2C3C7DA6-57E7-4612-8C52-80E368906256}", fields.GetShared("Validator Bar"));
        }

        [Fact]
        public async Task TreeListExFixtureNormalizesLineBreaksToPipes()
        {
            var repository = await YamlRepository.CreateAsync(
                FixtureRoot(),
                new FieldNormalizationSettings(new[] { "TreeListEx" }, Array.Empty<Guid>()));

            var fields = await repository.GetFieldsAsync(
                Guid.Parse("22222222-2222-2222-2222-222222222222"),
                new StubPathContext());

            Assert.Equal("{60D73634-20C1-46B6-B654-897C5EC26ED3}|{2C3C7DA6-57E7-4612-8C52-80E368906256}", fields.GetShared("Tree List Ex"));
        }

        [Fact]
        public async Task YamlRepositoryProvider_UsesExplicitOptions()
        {
            var provider = new YamlRepositoryProvider(options: new YamlRepositoryOptions
            {
                FieldNormalization = new FieldNormalizationOptions
                {
                    PipeDelimitedFieldTypes = new[] { "TreeListEx" }
                }
            });

            var repository = await provider.CreateAsync(FixtureRoot());
            var fields = await repository.GetFieldsAsync(
                Guid.Parse("22222222-2222-2222-2222-222222222222"),
                new StubPathContext());

            Assert.Equal("{60D73634-20C1-46B6-B654-897C5EC26ED3}|{2C3C7DA6-57E7-4612-8C52-80E368906256}", fields.GetShared("Tree List Ex"));
        }

        [Fact]
        public async Task ParentAndChildItemsResolveEachOther()
        {
            var repository = await YamlRepository.CreateAsync(FixtureRoot(), FieldNormalizationSettings.Empty);

            var context = new StubPathContext();

            var parentByPath = repository.GetByPath("/sitecore/content/Parent Item");
            Assert.NotNull(parentByPath);
            Assert.Equal(Guid.Parse("33333333-3333-3333-3333-333333333333"), parentByPath.Id);

            var childData = await repository.GetByIdAsync(Guid.Parse("44444444-4444-4444-4444-444444444444"), context);
            var child = ResolvedItem.FromSourceData(repository, context, childData);
            Assert.NotNull(child);
            Assert.Equal(Guid.Parse("33333333-3333-3333-3333-333333333333"), child.ParentId);
            Assert.NotNull(child.Parent);
            Assert.Equal(Guid.Parse("33333333-3333-3333-3333-333333333333"), child.Parent.Id);
            Assert.Equal("Parent Item", child.Parent.Name);

            var parentData = await repository.GetByIdAsync(Guid.Parse("33333333-3333-3333-3333-333333333333"), context);
            var parent = ResolvedItem.FromSourceData(repository, context, parentData);
            Assert.NotNull(parent);
            Assert.Single(parent.Children);
            Assert.Equal(child.Id, parent.Children[0].Id);
            Assert.Equal("Child Item", parent.Children[0].Name);
        }

        private static string FixtureRoot()
        {
            return Path.Combine(AppContext.BaseDirectory, "NeutralFixtures");
        }

        private static string FixtureFile(params string[] parts)
        {
            var path = Path.Combine(FixtureRoot(), Path.Combine(parts));
            if (!File.Exists(path))
                throw new FileNotFoundException($"Fixture file not found: {path}", path);

            return path;
        }

        private sealed class StubPathContext : IPathContext
        {
            public IItem SourceItem => null;
            public IItem TargetItem => null;
            public IItem RootItem => null;
            public string RootPath => string.Empty;
            public Guid? RootId => null;
            public bool IncludeRoot => false;
            public bool IncludeChildren => false;
            public bool IncludeDescendants => false;
            public bool EnableFieldCache => false;
            public string Path => string.Empty;
        }
    }
}
