using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Nevnet.Sitecore.Migration.Cli;
using Nevnet.Sitecore.Migration.Hosting;
using Nevnet.Sitecore.Migration.Runtime;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.Yaml;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Nevnet.Sitecore.Migration.Tests.RuntimeTests
{
    public class CliCompositionTests
    {
        [Fact]
        public void NormalizeArguments_GroupsEntryPointValuesAfterOption()
        {
            var normalized = Program.NormalizeArguments(new[]
            {
                "generate",
                "-e",
                "tests.settings,",
                "tests.layout",
                "-s",
                "source-root"
            });

            Assert.Equal(new[]
            {
                "generate",
                "-e",
                "tests.settings, tests.layout",
                "-s",
                "source-root"
            }, normalized);
        }

        [Fact]
        public void NormalizeEntryPoints_SplitsCommaDelimitedNamesAndTrimsWhitespace()
        {
            var normalized = Program.NormalizeEntryPoints(new[]
            {
                "tests.settings, tests.layout",
                " tests.content "
            });

            Assert.Equal(new[]
            {
                "tests.settings",
                "tests.layout",
                "tests.content"
            }, normalized);
        }

        [Fact]
        public void AddMigrationApp_RegistersAppRuntimeAndYamlProvider()
        {
            var configuration = CreateYamlConfiguration();
            var services = new ServiceCollection()
                .AddLogging()
                .AddMigrationApp(configuration);

            using var provider = services.BuildServiceProvider();

            var app = provider.GetRequiredService<MigrationApp>();
            var runtime = provider.GetRequiredService<MigrationRuntime>();
            var itemProviders = provider.GetServices<IRepositoryProvider>().ToArray();
            var yamlProvider = provider.GetRequiredService<YamlRepositoryProvider>();
            var yamlOptions = provider.GetRequiredService<IOptions<YamlRepositoryOptions>>().Value;

            Assert.NotNull(app);
            Assert.NotNull(runtime);
            Assert.NotNull(yamlProvider);
            Assert.Single(itemProviders);
            Assert.IsType<Nevnet.Sitecore.Migration.Yaml.YamlRepositoryProvider>(itemProviders[0]);
            Assert.Contains("Checklist", yamlOptions.FieldNormalization.PipeDelimitedFieldTypes);
            Assert.Contains("TreeListEx", yamlOptions.FieldNormalization.PipeDelimitedFieldTypes);
        }

        [Fact]
        public void YamlRepositoryOptions_BindsFromConfiguration()
        {
            var configuration = CreateYamlConfiguration();
            var services = new ServiceCollection()
                .AddLogging()
                .AddYamlMigrationProvider(configuration);

            using var provider = services.BuildServiceProvider();

            var yamlOptions = provider.GetRequiredService<IOptions<YamlRepositoryOptions>>().Value;
            var settings = yamlOptions.ToFieldNormalizationSettings();

            Assert.Equal(new[] { "Checklist", "TreeListEx" }, yamlOptions.FieldNormalization.PipeDelimitedFieldTypes);
            Assert.Equal(new[]
            {
                "12C33F3F-86C5-43A5-AEB4-5598CEC45116",
                "A0CB3965-8884-4C7A-8815-B6B2E5CED162"
            }, yamlOptions.FieldNormalization.SeededFieldIds);
            Assert.True(settings.IsPipeDelimitedFieldType("treelistex"));
            Assert.True(settings.IsSeededFieldId(System.Guid.Parse("12C33F3F-86C5-43A5-AEB4-5598CEC45116")));
        }

        [Fact]
        public void YamlRepositoryOptions_UsesBuiltInDefaultsWhenConfigurationIsEmpty()
        {
            var options = new YamlRepositoryOptions();
            var settings = options.ToFieldNormalizationSettings();

            Assert.True(settings.IsPipeDelimitedFieldType("Checklist"));
            Assert.True(settings.IsPipeDelimitedFieldType("TreelistEx"));
            Assert.True(settings.IsSeededFieldId(System.Guid.Parse("12C33F3F-86C5-43A5-AEB4-5598CEC45116")));
        }

        [Fact]
        public void CreateHostBuilder_ResolvesAppRuntimeAndYamlProvider()
        {
            using var host = Program.CreateHostBuilder(System.Array.Empty<string>()).Build();

            var app = host.Services.GetRequiredService<MigrationApp>();
            var runtime = host.Services.GetRequiredService<MigrationRuntime>();
            var itemProviders = host.Services.GetServices<IRepositoryProvider>().ToArray();
            var yamlOptions = host.Services.GetRequiredService<IOptions<YamlRepositoryOptions>>().Value;
            var settings = yamlOptions.ToFieldNormalizationSettings();

            Assert.NotNull(app);
            Assert.NotNull(runtime);
            Assert.Single(itemProviders);
            Assert.IsType<YamlRepositoryProvider>(itemProviders[0]);
            Assert.True(settings.IsPipeDelimitedFieldType("TreeListEx"));
            Assert.True(settings.IsSeededFieldId(System.Guid.Parse("12C33F3F-86C5-43A5-AEB4-5598CEC45116")));
        }

        [Fact]
        public void CreateHostBuilder_AcceptsMigrationCommandArguments()
        {
            using var host = Program.CreateHostBuilder(new[]
            {
                "generate",
                "-s",
                "source-root",
                "-e",
                "tests.content"
            }).Build();

            Assert.NotNull(host.Services.GetRequiredService<MigrationApp>());
        }

        private static IConfiguration CreateYamlConfiguration()
        {
            return new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string>
                {
                    ["Providers:Yaml:FieldNormalization:PipeDelimitedFieldTypes:0"] = "Checklist",
                    ["Providers:Yaml:FieldNormalization:PipeDelimitedFieldTypes:1"] = "TreeListEx",
                    ["Providers:Yaml:FieldNormalization:SeededFieldIds:0"] = "12C33F3F-86C5-43A5-AEB4-5598CEC45116",
                    ["Providers:Yaml:FieldNormalization:SeededFieldIds:1"] = "A0CB3965-8884-4C7A-8815-B6B2E5CED162"
                })
                .Build();
        }
    }
}

