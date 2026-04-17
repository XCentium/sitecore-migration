using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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

        public static FieldContainer GetFields(this SourceItem item, string[] fieldNames = null, Dictionary<string, string> renameFields = null, bool includeStandardValues = false)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));

            var raw = item.Fields;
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

        public static string GetFieldValue(this SourceItem item, string fieldName, int? version = null, string language = null)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));

            var fields = item.Fields;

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

        public static IEnumerable<Guid> GetReferenceIds(this SourceItem item, string fieldName, int? version = null, string language = null)
        {
            var value = item.GetFieldValue(fieldName, version, language);
            if (string.IsNullOrWhiteSpace(value))
                yield break;

            foreach (var token in value
                .Split(new[] { '|', '\r', '\n', ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x)))
            {
                var normalized = token.Trim('{', '}', '"', '\'');
                if (Guid.TryParse(normalized, out var id))
                    yield return id;
            }
        }

        public static SourceItem GetReference(this SourceItem item, string fieldName, int? version = null, string language = null)
        {
            var referenceId = item.GetReferenceIds(fieldName, version, language).FirstOrDefault();
            return referenceId == Guid.Empty ? null : item.Repository.GetById(referenceId, item.Context);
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
    }
}
