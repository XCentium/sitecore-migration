using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Instructions;

namespace Nevnet.Sitecore.Migration.Source
{
    public static class SourceItemExtensions
    {
        public static readonly string[] SystemFields = new[]
        {
            "__Workflow", "__Workflow state",
            "__Sortorder", "__Display name",
            "__Created", "__Created by", "__Owner", "__Updated",
            "__Publish", "__Unpublish", "__Valid from", "__Valid to",
            "__Never publish", "__Masters", "__Standard values",
            "__Icon", "__Help"
        };

        public static async Task<FieldContainer> GetFieldsAsync(this ISourceItem item, string[] fieldNames = null, Dictionary<string, string> renameFields = null, bool includeStandardValues = false, CancellationToken cancellationToken = default)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));

            var raw = await item.GetFieldsAsync(cancellationToken).ConfigureAwait(false);
            var result = new FieldContainer();

            bool Include(string fieldName, string value)
            {
                if (string.IsNullOrWhiteSpace(fieldName))
                    return false;

                if (!includeStandardValues && string.IsNullOrWhiteSpace(value))
                    return false;

                if (fieldNames != null && !fieldNames.Any(fn => fn.Equals(fieldName, StringComparison.OrdinalIgnoreCase)))
                    return false;

                if (fieldNames == null && fieldName.StartsWith("__", StringComparison.Ordinal) && !SystemFields.Contains(fieldName))
                    return false;

                return true;
            }

            foreach (var field in raw.Shared ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))
            {
                if (!Include(field.Key, field.Value))
                    continue;

                result.SetShared(RenameField(field.Key, renameFields), field.Value);
            }

            foreach (var language in raw.Unversioned ?? new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase))
            {
                foreach (var field in language.Value)
                {
                    if (!Include(field.Key, field.Value))
                        continue;

                    result.SetUnversioned(language.Key, RenameField(field.Key, renameFields), field.Value);
                }
            }

            foreach (var language in raw.Versioned ?? new Dictionary<string, Dictionary<string, Dictionary<string, string>>>(StringComparer.OrdinalIgnoreCase))
            {
                foreach (var version in language.Value)
                {
                    foreach (var field in version.Value)
                    {
                        if (!Include(field.Key, field.Value))
                            continue;

                        result.SetVersioned(language.Key, version.Key, RenameField(field.Key, renameFields), field.Value);
                    }
                }
            }

            return result.Prune();
        }

        public static CreateItemInstruction ToCreateItemInstruction(this ISourceItem item, string itemId = null, string name = null, string parentId = null, string templateId = null)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));

            return new CreateItemInstruction
            {
                ItemId = itemId ?? item.Id.ToString("B").ToUpperInvariant(),
                Name = name ?? item.Name,
                Parent = parentId ?? item.ParentId.ToString("B").ToUpperInvariant(),
                TemplateId = ParseTemplateId(templateId, item)
            };
        }

        public static async Task<string> GetFieldValueAsync(this ISourceItem item, string fieldName, int? version = null, string language = null, CancellationToken cancellationToken = default)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));

            var fields = await item.GetFieldsAsync(cancellationToken).ConfigureAwait(false);

            if (fields.TryGetShared(fieldName, out var sharedValue))
                return sharedValue;

            if (!string.IsNullOrWhiteSpace(language) && version.HasValue && fields.TryGetVersioned(language, version.Value, fieldName, out var versionedValue))
                return versionedValue;

            if (!string.IsNullOrWhiteSpace(language) && fields.TryGetUnversioned(language, fieldName, out var unversionedValue))
                return unversionedValue;

            if (fields.Unversioned != null)
            {
                foreach (var lang in fields.Unversioned.Values)
                    if (lang.TryGetValue(fieldName, out var value))
                        return value;
            }

            if (fields.Versioned != null)
            {
                foreach (var lang in fields.Versioned)
                {
                    var latestVersion = lang.Value.Keys
                        .OrderByDescending(ParseVersionKey)
                        .FirstOrDefault();
                    if (lang.Value.TryGetValue(latestVersion, out var map) && map.TryGetValue(fieldName, out var value))
                        return value;
                }
            }

            return null;
        }

        public static async Task<IReadOnlyList<Guid>> GetReferenceIdsAsync(this ISourceItem item, string fieldName, int? version = null, string language = null, CancellationToken cancellationToken = default)
        {
            var value = await item.GetFieldValueAsync(fieldName, version, language, cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(value))
                return Array.Empty<Guid>();

            var ids = new List<Guid>();
            foreach (var token in value
                .Split(new[] { '|', '\r', '\n', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x)))
            {
                var normalized = token.Trim('{', '}', '"', '\'');
                if (Guid.TryParse(normalized, out var id))
                    ids.Add(id);
            }

            return ids;
        }

        public static async Task<ISourceItem> GetReferenceAsync(this ISourceItem item, string fieldName, int? version = null, string language = null, CancellationToken cancellationToken = default)
        {
            var referenceId = (await item.GetReferenceIdsAsync(fieldName, version, language, cancellationToken).ConfigureAwait(false)).FirstOrDefault();
            return referenceId == Guid.Empty ? null : await item.Repository.GetByIdAsync(referenceId, item.Context, cancellationToken).ConfigureAwait(false);
        }

        public static string RenameField(string fieldName, IDictionary<string, string> fieldMap)
        {
            return fieldMap?.TryGetValue(fieldName, out var newName) == true ? newName : fieldName;
        }

        private static int ParseVersionKey(string version)
        {
            if (string.Equals(version, FieldContainer.FirstVersionKey, StringComparison.OrdinalIgnoreCase))
                return 1;

            return int.TryParse(version, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : int.MinValue;
        }

        private static Guid ParseTemplateId(string templateId, ISourceItem item)
        {
            if (Guid.TryParse(templateId, out var parsed))
                return parsed;

            return item?.TemplateId ?? Guid.Empty;
        }
    }
}
