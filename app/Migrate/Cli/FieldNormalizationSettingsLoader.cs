using Nevnet.Sitecore.Migration.Sdk.Source;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Linq;

namespace Nevnet.Sitecore.Migration.Cli
{
    internal static class FieldNormalizationSettingsLoader
    {
        public static FieldNormalizationSettings Load()
        {
            var configFile = ResolveConfigFilePath();
            if (string.IsNullOrWhiteSpace(configFile) || !File.Exists(configFile))
                return FieldNormalizationSettings.Empty;

            var document = XDocument.Load(configFile);
            var fieldTypes = ReadPipeDelimitedFieldTypes(document)
                .Select(ReadFieldType)
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .Select(item => item.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var seededFieldIds = ReadSeededFieldIds(document)
                .Select(ReadFieldId)
                .Where(item => item.HasValue && item.Value != Guid.Empty)
                .Select(item => item.Value)
                .Distinct()
                .ToArray();

            return new FieldNormalizationSettings(fieldTypes, seededFieldIds);
        }

        private static IEnumerable<XElement> ReadPipeDelimitedFieldTypes(XDocument document)
        {
            if (document?.Root == null)
                return Array.Empty<XElement>();

            return document.Root
                .Element("fieldNormalization")?
                .Element("pipeDelimitedFieldTypes")?
                .Elements("add")
                ?? Array.Empty<XElement>();
        }

        private static IEnumerable<XElement> ReadSeededFieldIds(XDocument document)
        {
            if (document?.Root == null)
                return Array.Empty<XElement>();

            return document.Root
                .Element("fieldNormalization")?
                .Element("seededFieldIds")?
                .Elements("add")
                ?? Array.Empty<XElement>();
        }

        private static string ReadFieldType(XElement element)
        {
            if (element == null)
                return string.Empty;

            var name = (string)element.Attribute("name");
            if (!string.IsNullOrWhiteSpace(name))
                return name.Trim();

            var type = (string)element.Attribute("type");
            if (!string.IsNullOrWhiteSpace(type))
                return type.Trim();

            var value = (string)element.Attribute("value");
            if (!string.IsNullOrWhiteSpace(value))
                return value.Trim();

            var text = (element.Value ?? string.Empty).Trim();
            return text;
        }

        private static Guid? ReadFieldId(XElement element)
        {
            if (element == null)
                return null;

            var id = (string)element.Attribute("id");
            if (!string.IsNullOrWhiteSpace(id))
            {
                if (Guid.TryParse(id.Trim().Trim('{', '}'), out var fieldId))
                    return fieldId;

                throw new InvalidDataException($"Invalid seeded field ID in App.config: '{id}'.");
            }

            var name = (string)element.Attribute("name");
            if (!string.IsNullOrWhiteSpace(name))
            {
                if (Guid.TryParse(name.Trim().Trim('{', '}'), out var fieldId))
                    return fieldId;

                throw new InvalidDataException($"Invalid seeded field ID in App.config: '{name}'.");
            }

            var value = (string)element.Attribute("value");
            if (!string.IsNullOrWhiteSpace(value))
            {
                if (Guid.TryParse(value.Trim().Trim('{', '}'), out var fieldId))
                    return fieldId;

                throw new InvalidDataException($"Invalid seeded field ID in App.config: '{value}'.");
            }

            var text = (element.Value ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(text))
                return null;

            if (Guid.TryParse(text.Trim('{', '}'), out var parsed))
                return parsed;

            throw new InvalidDataException($"Invalid seeded field ID in App.config: '{text}'.");
        }

        private static string ResolveConfigFilePath()
        {
            var explicitConfigFile = AppDomain.CurrentDomain?.GetData("APP_CONFIG_FILE") as string;
            if (!string.IsNullOrWhiteSpace(explicitConfigFile) && File.Exists(explicitConfigFile))
                return explicitConfigFile;

            var entryAssembly = Assembly.GetEntryAssembly();
            var baseDirectory = AppContext.BaseDirectory;

            if (entryAssembly != null)
            {
                var entryName = entryAssembly.GetName().Name;

                if (!string.IsNullOrWhiteSpace(entryName))
                {
                    var candidates = new[]
                    {
                        Path.Combine(baseDirectory, entryName + ".exe.config"),
                        Path.Combine(baseDirectory, entryName + ".dll.config"),
                        Path.Combine(baseDirectory, entryName + ".config")
                    };

                    foreach (var candidate in candidates)
                    {
                        if (File.Exists(candidate))
                            return candidate;
                    }
                }
            }

            return string.Empty;
        }
    }
}
