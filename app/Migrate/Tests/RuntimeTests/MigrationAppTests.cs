using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nevnet.Sitecore.Migration.Hosting;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Yaml;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class MigrationAppTests
    {
        [Fact]
        public void Create_ResolvesRuntimeWithYamlDefaults()
        {
            using var app = MigrationApp.Create();

            Assert.NotNull(app.Runtime);
        }

        [Fact]
        public void AddMigrationApp_ExplicitProviderRegistrationOverridesConfiguration()
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string>
                {
                    ["Providers:Yaml:FieldNormalization:PipeDelimitedFieldTypes:0"] = "Checklist"
                })
                .Build();

            var services = new ServiceCollection()
                .AddLogging()
                .AddMigrationApp(configuration, options =>
                {
                    options.ConfigureServices = providerServices => providerServices.AddYamlMigrationProvider(new YamlRepositoryOptions
                    {
                        FieldNormalization = new FieldNormalizationOptions
                        {
                            PipeDelimitedFieldTypes = new[] { "TreelistEx" }
                        }
                    });
                });

            using var provider = services.BuildServiceProvider();

            var yamlOptions = provider.GetRequiredService<IOptions<YamlRepositoryOptions>>().Value;

            Assert.Equal(new[] { "TreelistEx" }, yamlOptions.FieldNormalization.PipeDelimitedFieldTypes);
        }

        [Fact]
        public async Task GenerateBatchAsync_BuildsSourceIndexOnceAndWritesNamedOutputs()
        {
            var source = new FakeItemRepository("source")
                .AddItem(InstructionGeneratorTestData.RootData, InstructionGeneratorTestData.SourceFields);

            var provider = new FakeItemRepositoryProvider("test")
            {
                IndexableRepository = source
            };

            using var app = MigrationApp.Create(new MigrationAppOptions
            {
                Providers = new[] { provider }
            });

            var outputFolder = CreateTempFolder();

            try
            {
                var outputPaths = await app.GenerateBatchAsync(new MigrationBatchOptions
                {
                    SourcePath = "source-root",
                    ProviderName = "test",
                    OutputFolder = outputFolder
                }, new[]
                {
                    MigrationBatchEntry.Create("content", CreateRootInstruction),
                    MigrationBatchEntry.Create("layout", CreateRootInstruction)
                });

                Assert.Equal(1, provider.CreateIndexableAsyncCalls);
                Assert.Equal(2, outputPaths.Count);
                Assert.Contains(Path.Combine(outputFolder, "content.ndjson"), outputPaths);
                Assert.Contains(Path.Combine(outputFolder, "layout.ndjson"), outputPaths);
                Assert.All(outputPaths, path =>
                {
                    var line = Assert.Single(File.ReadAllLines(path));
                    var instruction = JsonSerializer.Deserialize<CreateItemInstruction>(line);
                    Assert.Equal("CreateItem", instruction.Action);
                });
            }
            finally
            {
                TryDeleteDirectory(outputFolder);
            }
        }

        [Fact]
        public async Task GenerateBatchAsync_RejectsDuplicateOutputNamesBeforeBuildingIndex()
        {
            var provider = new FakeItemRepositoryProvider("test")
            {
                IndexableRepository = new FakeItemRepository("source")
            };

            using var app = MigrationApp.Create(new MigrationAppOptions
            {
                Providers = new[] { provider }
            });

            await Assert.ThrowsAsync<InvalidOperationException>(() => app.GenerateBatchAsync(new MigrationBatchOptions
            {
                SourcePath = "source-root",
                ProviderName = "test",
                OutputFolder = CreateTempFolder()
            }, new[]
            {
                MigrationBatchEntry.Create("content", CreateRootInstruction),
                MigrationBatchEntry.Create("content", CreateRootInstruction)
            }));

            Assert.Equal(0, provider.CreateIndexableAsyncCalls);
        }

        private static void CreateRootInstruction(IMigrationBuilder builder)
        {
            builder.Path(InstructionGeneratorTestData.RootData.Path)
                .RootOnly()
                .CreateItem();
        }

        private static string CreateTempFolder()
        {
            return Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        }

        private static void TryDeleteDirectory(string path)
        {
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
    }
}
