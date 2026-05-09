using Microsoft.Extensions.DependencyInjection;
using Nevnet.Sitecore.Migration.Cli;
using Nevnet.Sitecore.Migration.Runtime;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.Yaml;
using System;
using System.IO;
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
        public void AddMigrationRuntime_RegistersRuntimeAndYamlProvider()
        {
            var services = new ServiceCollection()
                .AddMigrationLogging()
                .AddYamlMigrationProvider()
                .AddMigrationRuntime();

            using var provider = services.BuildServiceProvider();

            var runtime = provider.GetRequiredService<MigrationRuntime>();
            var itemProviders = provider.GetServices<IRepositoryProvider>().ToArray();

            Assert.NotNull(runtime);
            Assert.Single(itemProviders);
            Assert.IsType<Nevnet.Sitecore.Migration.Yaml.YamlRepositoryProvider>(itemProviders[0]);
        }

        [Fact]
        public void YamlRepositoryOptions_LoadFromConfiguration_ReadsProviderSettings()
        {
            var configPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".config");

            try
            {
                File.WriteAllText(configPath, @"<?xml version=""1.0"" encoding=""utf-8""?>
<configuration>
  <configSections>
    <section name=""providers"" type=""Nevnet.Sitecore.Migration.Yaml.Configuration.YamlProvidersSection, Nevnet.Sitecore.Migration.Yaml"" />
  </configSections>
  <providers>
    <provider name=""yaml"">
      <fieldNormalization>
        <pipeDelimitedFieldTypes>
          <add name=""Checklist"" />
          <add name=""TreeListEx"" />
        </pipeDelimitedFieldTypes>
        <seededFieldIds>
          <add id=""{12C33F3F-86C5-43A5-AEB4-5598CEC45116}"" />
          <add id=""{A0CB3965-8884-4C7A-8815-B6B2E5CED162}"" />
        </seededFieldIds>
      </fieldNormalization>
    </provider>
    <provider name=""itemservice"">
      <endpoint>https://example.invalid</endpoint>
    </provider>
  </providers>
</configuration>");

                var yamlOptions = YamlRepositoryOptions.LoadFromConfiguration(configPath);
                Assert.Equal(new[] { "Checklist", "TreeListEx" }, yamlOptions.FieldNormalizationSettings.PipeDelimitedFieldTypes);
                Assert.Equal(new[]
                {
                    Guid.Parse("12C33F3F-86C5-43A5-AEB4-5598CEC45116"),
                    Guid.Parse("A0CB3965-8884-4C7A-8815-B6B2E5CED162")
                }, yamlOptions.FieldNormalizationSettings.SeededFieldIds);
            }
            finally
            {
                if (File.Exists(configPath))
                    File.Delete(configPath);
            }
        }
    }
}

