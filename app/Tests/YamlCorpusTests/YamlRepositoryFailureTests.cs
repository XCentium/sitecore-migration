using System;
using System.IO;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.Yaml;
using Nevnet.Sitecore.Migration.Yaml.Source;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.YamlCorpusTests
{
    public sealed class YamlRepositoryFailureTests
    {
        [Fact]
        public async Task CreateAsyncThrowsForMissingRootDirectory()
        {
            var missingRoot = Path.Combine(FixtureRoot(), "does-not-exist");

            await Assert.ThrowsAsync<DirectoryNotFoundException>(() => YamlRepository.CreateAsync(missingRoot, FieldNormalizationSettings.Empty));
        }

        [Fact]
        public async Task FromIndexAsyncThrowsForMissingIndexFile()
        {
            var missingIndex = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".bin");

            await Assert.ThrowsAsync<FileNotFoundException>(() => YamlRepository.FromIndexAsync(missingIndex, FieldNormalizationSettings.Empty));
        }

        [Fact]
        public async Task MissingFieldIdThrowsWhenLoadingFields()
        {
            var repository = await YamlRepository.CreateAsync(FixtureRoot(), FieldNormalizationSettings.Empty);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                repository.GetFieldsAsync(
                    Guid.Parse("dddddddd-4444-4444-4444-dddddddddddd"),
                    new StubPathContext()));

            Assert.Contains("Cannot resolve field definition id", ex.Message);
        }

        [Fact]
        public async Task MissingFieldTypeThrowsWhenLoadingFields()
        {
            var repository = await YamlRepository.CreateAsync(FixtureRoot(), FieldNormalizationSettings.Empty);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                repository.GetFieldsAsync(
                    Guid.Parse("bbbbbbbb-2222-2222-2222-bbbbbbbbbbbb"),
                    new StubPathContext()));

            Assert.Contains("Type field is missing or empty", ex.Message);
        }

        [Fact]
        public async Task UnversionedBlobFieldThrowsWhenLoadingFields()
        {
            var repository = await YamlRepository.CreateAsync(FixtureRoot(), FieldNormalizationSettings.Empty);

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                repository.GetFieldsAsync(
                    Guid.Parse("cccccccc-3333-3333-3333-cccccccccccc"),
                    new StubPathContext()));

            Assert.Contains("Blob fields are not supported in unversioned scope", ex.Message);
        }

        private static string FixtureRoot()
        {
            return Path.Combine(AppContext.BaseDirectory, "NeutralFixtures");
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
