using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.Yaml.Configuration;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;

namespace Nevnet.Sitecore.Migration.Yaml
{
    public sealed class YamlRepositoryOptions
    {
        public FieldNormalizationSettings FieldNormalizationSettings { get; set; } = FieldNormalizationSettings.Empty;

        public static YamlRepositoryOptions LoadFromConfiguration(string configurationFilePath = null)
        {
            var providersSection = LoadProvidersSection(configurationFilePath);
            if (providersSection == null)
                return new YamlRepositoryOptions();

            var providerElement = providersSection.Providers["yaml"];
            if (providerElement == null)
                return new YamlRepositoryOptions();

            return FromConfiguration(providerElement);
        }

        private static YamlRepositoryOptions FromConfiguration(YamlProviderElement providerElement)
        {
            var fieldNormalizationElement = providerElement?.FieldNormalization;
            if (fieldNormalizationElement == null)
                return new YamlRepositoryOptions();

            return new YamlRepositoryOptions
            {
                FieldNormalizationSettings = new FieldNormalizationSettings(
                    ParseNameCollection(fieldNormalizationElement.PipeDelimitedFieldTypes),
                    ParseGuidCollection(fieldNormalizationElement.SeededFieldIds))
            };
        }

        private static YamlProvidersSection LoadProvidersSection(string configurationFilePath)
        {
            foreach (var path in GetCandidateConfigurationPaths(configurationFilePath))
            {
                if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                    continue;

                var map = new ExeConfigurationFileMap
                {
                    ExeConfigFilename = path
                };

                var configuration = ConfigurationManager.OpenMappedExeConfiguration(map, ConfigurationUserLevel.None);
                return configuration.GetSection("providers") as YamlProvidersSection;
            }

            return null;
        }

        private static IEnumerable<string> GetCandidateConfigurationPaths(string configurationFilePath)
        {
            if (!string.IsNullOrWhiteSpace(configurationFilePath))
            {
                yield return configurationFilePath;
                yield break;
            }

            var configurationFile = AppDomain.CurrentDomain.GetData("APP_CONFIG_FILE") as string;
            if (!string.IsNullOrWhiteSpace(configurationFile))
                yield return configurationFile;

            var friendlyName = AppDomain.CurrentDomain.FriendlyName;
            if (!string.IsNullOrWhiteSpace(friendlyName))
            {
                yield return Path.Combine(AppContext.BaseDirectory, friendlyName + ".config");
                yield return Path.Combine(AppContext.BaseDirectory, "Migrate.exe.config");
                yield return Path.Combine(AppContext.BaseDirectory, "App.config");
            }
        }

        private static IEnumerable<string> ParseNameCollection(YamlNameCollectionElementCollection collection)
        {
            if (collection == null)
                return Array.Empty<string>();

            return collection
                .Cast<YamlNameElement>()
                .Select(element => element.Name)
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value.Trim())
                .ToArray();
        }

        private static IEnumerable<Guid> ParseGuidCollection(YamlGuidCollectionElementCollection collection)
        {
            if (collection == null)
                return Array.Empty<Guid>();

            return collection
                .Cast<YamlGuidElement>()
                .Select(element => element.Id)
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => Guid.TryParse(value, out var id) ? id : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .ToArray();
        }
    }
}
