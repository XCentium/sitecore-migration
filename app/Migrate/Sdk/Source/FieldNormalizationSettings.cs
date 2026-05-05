using System;
using System.Collections.Generic;
using System.Linq;

namespace Nevnet.Sitecore.Migration.Sdk.Source
{
    public sealed class FieldNormalizationSettings
    {
        public static readonly FieldNormalizationSettings Empty = new FieldNormalizationSettings(Array.Empty<string>(), Array.Empty<Guid>());

        private readonly HashSet<string> pipeDelimitedFieldTypes;
        private readonly HashSet<Guid> seededFieldIds;

        public FieldNormalizationSettings(IEnumerable<string> pipeDelimitedFieldTypes, IEnumerable<Guid> seededFieldIds)
        {
            this.pipeDelimitedFieldTypes = new HashSet<string>(
                (pipeDelimitedFieldTypes ?? Array.Empty<string>())
                    .Where(item => !string.IsNullOrWhiteSpace(item))
                    .Select(item => item.Trim()),
                StringComparer.OrdinalIgnoreCase);
            this.seededFieldIds = new HashSet<Guid>(
                (seededFieldIds ?? Array.Empty<Guid>())
                    .Where(item => item != Guid.Empty));
        }

        public IReadOnlyCollection<string> PipeDelimitedFieldTypes => pipeDelimitedFieldTypes;
        public IReadOnlyCollection<Guid> SeededFieldIds => seededFieldIds;

        public bool IsPipeDelimitedFieldType(string fieldTypeName)
        {
            return !string.IsNullOrWhiteSpace(fieldTypeName) &&
                pipeDelimitedFieldTypes.Contains(fieldTypeName.Trim());
        }

        public bool IsSeededFieldId(Guid fieldId)
        {
            return fieldId != Guid.Empty &&
                seededFieldIds.Contains(fieldId);
        }
    }
}
