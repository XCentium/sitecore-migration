using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Instructions;

namespace Nevnet.Sitecore.Migration.Sdk.Source
{
    public static class ItemExtensions
    {
        public static readonly string[] SystemFields = new[]
        {
            "__Workflow", "__Workflow state",
            "__Sortorder", "__Display name",
            "__Created", "__Created by", "__Owner", "__Updated",
            "__Publish", "__Unpublish", "__Valid from", "__Valid to",
            "__Never publish", "__Masters", "__Standard values",
            "__Icon", "__Help", "__Base template"
        };

        internal static async Task<FieldContainer> GetFieldsAsync(this IItem item, string[] fieldNames = null, Dictionary<string, string> renameFields = null, CancellationToken cancellationToken = default)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));

            async Task<FieldContainer> LoadAsync()
            {
                var raw = await item.Repository.GetFieldsAsync(item.Id, item.Context, cancellationToken).ConfigureAwait(false);
                return ProjectFields(raw, fieldNames, renameFields);
            }

            if (item is ResolvedItem resolved && resolved.TargetBacked)
                return await item.Context.GetOrAddTargetFieldsAsync(item.Id, LoadAsync, cancellationToken).ConfigureAwait(false);

            return await item.Context.GetOrAddSourceFieldsAsync(item.Id, LoadAsync, cancellationToken).ConfigureAwait(false);
        }

        private static FieldContainer ProjectFields(FieldContainer raw, string[] fieldNames, Dictionary<string, string> renameFields)
        {
            raw = raw ?? new FieldContainer();
            var result = new FieldContainer();

            bool Include(string fieldName, string value)
            {
                if (string.IsNullOrWhiteSpace(fieldName))
                    return false;

                if (fieldNames != null && !fieldNames.Any(fn => fn.Equals(fieldName, StringComparison.OrdinalIgnoreCase)))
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

        public static CreateItemInstruction ToCreateItemInstruction(this IItem item, string itemId = null, string name = null, string parentId = null, string templateId = null)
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

        internal static async Task<string> GetFieldValueAsync(this IItem item, string fieldName, int? version = null, string language = null, CancellationToken cancellationToken = default)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));

            var fields = await GetFieldsAsync(item, fieldNames: null, renameFields: null, cancellationToken).ConfigureAwait(false);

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

        internal static async Task<IReadOnlyList<Guid>> GetReferenceIdsAsync(this IItem item, string fieldName, int? version = null, string language = null, CancellationToken cancellationToken = default)
        {
            var value = await GetFieldValueAsync(item, fieldName, version, language, cancellationToken).ConfigureAwait(false);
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

        internal static async Task<IItem> GetReferenceAsync(this IItem item, string fieldName, int? version = null, string language = null, CancellationToken cancellationToken = default)
        {
            var referenceId = (await GetReferenceIdsAsync(item, fieldName, version, language, cancellationToken).ConfigureAwait(false)).FirstOrDefault();
            if (referenceId == Guid.Empty)
                return null;

            var reference = await item.Repository.GetByIdAsync(referenceId, item.Context, cancellationToken).ConfigureAwait(false);
            return item is ResolvedItem resolved && resolved.TargetBacked
                ? ResolvedItem.FromTargetData(item.Repository, item.Context, reference)
                : ResolvedItem.FromSourceData(item.Repository, item.Context, reference);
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

        private static Guid ParseTemplateId(string templateId, IItem item)
        {
            if (Guid.TryParse(templateId, out var parsed))
                return parsed;

            return item?.TemplateId ?? Guid.Empty;
        }
    }
}
