using System;
using System.Collections.Generic;
using System.Linq;

namespace Nevnet.Sitecore.Migration.Yaml
{
    public sealed class YamlRepositoryOptions
    {
        public FieldNormalizationOptions FieldNormalization { get; set; } = new FieldNormalizationOptions();

        public FieldNormalizationSettings ToFieldNormalizationSettings()
        {
            return FieldNormalization?.ToFieldNormalizationSettings() ?? FieldNormalizationSettings.Empty;
        }
    }

    public sealed class FieldNormalizationOptions
    {
        private static readonly string[] DefaultPipeDelimitedFieldTypes =
        {
            "Checklist",
            "Multilist",
            "Multilist with Search",
            "Name Value List",
            "Tag Treelist",
            "Taglist",
            "Treelist",
            "TreelistEx",
            "Tree with Search",
            "Multiroot Treelist",
            "tree",
            "tree list"
        };

        private static readonly string[] DefaultSeededFieldIds =
        {
            "{12C33F3F-86C5-43A5-AEB4-5598CEC45116}",
            "{1172F251-DAD4-4EFB-A329-0C63500E4F1E}",
            "{A0CB3965-8884-4C7A-8815-B6B2E5CED162}"
        };

        public IEnumerable<string> PipeDelimitedFieldTypes { get; set; }
        public IEnumerable<string> SeededFieldIds { get; set; }

        public FieldNormalizationSettings ToFieldNormalizationSettings()
        {
            return new FieldNormalizationSettings(
                PipeDelimitedFieldTypes ?? DefaultPipeDelimitedFieldTypes,
                ParseSeededFieldIds(SeededFieldIds ?? DefaultSeededFieldIds));
        }

        private static IEnumerable<Guid> ParseSeededFieldIds(IEnumerable<string> values)
        {
            return (values ?? Array.Empty<string>())
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => Guid.TryParse(value, out var id) ? id : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .ToArray();
        }
    }
}
