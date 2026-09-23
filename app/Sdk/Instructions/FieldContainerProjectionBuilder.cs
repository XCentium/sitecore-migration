using System;
using System.Collections.Generic;
using System.Linq;

namespace Nevnet.Sitecore.Migration.Sdk.Instructions
{
    public sealed class FieldContainerBuilder : IFieldContainerSelector, IFieldContainerTransform
    {
        private enum VersionSelectionMode
        {
            None,
            Latest,
            First,
            Published
        }

        private readonly FieldContainer source;
        private readonly IReadOnlyDictionary<string, string> snapshotShared;
        private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> snapshotUnversioned;
        private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> snapshotVersioned;
        private readonly Dictionary<string, HashSet<string>> languageVersions = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> globalVersions = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<Action<FieldContainer>> operations = new();
        private bool includeShared = true;
        private VersionSelectionMode selectionMode;
        private readonly IReadOnlyDictionary<string, string> publishedVersions;
        private bool hasGlobalVersions;

        public FieldContainerBuilder(FieldContainer source)
            : this(source, null)
        {
        }

        internal FieldContainerBuilder(FieldContainer source, IReadOnlyDictionary<string, string> publishedVersions)
        {
            this.source = source?.Clone() ?? new FieldContainer();
            this.publishedVersions = CopyPublishedVersions(publishedVersions);
        }

        internal FieldContainerBuilder(
            IReadOnlyDictionary<string, string> shared,
            IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> unversioned,
            IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> versioned,
            IReadOnlyDictionary<string, string> publishedVersions)
        {
            snapshotShared = shared ?? throw new ArgumentNullException(nameof(shared));
            snapshotUnversioned = unversioned ?? throw new ArgumentNullException(nameof(unversioned));
            snapshotVersioned = versioned ?? throw new ArgumentNullException(nameof(versioned));
            this.publishedVersions = CopyPublishedVersions(publishedVersions);
        }

        public IFieldContainerSelector ForLanguage(string language, params int[] versions)
        {
            if (versions == null)
                return ForLanguage(language, (string[])null);

            return ForLanguage(language, versions.Select(version => version.ToString()).ToArray());
        }

        public IFieldContainerSelector ForLanguage(string language, params string[] versions)
        {
            if (string.IsNullOrWhiteSpace(language))
                return this;

            if (versions == null || versions.Length == 0)
            {
                languageVersions[language] = null;
                return this;
            }

            languageVersions[language] = new HashSet<string>(versions.Where(version => !string.IsNullOrWhiteSpace(version)), StringComparer.OrdinalIgnoreCase);
            return this;
        }

        public IFieldContainerSelector ForLanguages(params string[] languages)
        {
            if (languages == null)
                return this;

            foreach (var language in languages)
                ForLanguage(language, (string[])null);

            return this;
        }

        public IFieldContainerSelector ForVersion(int version)
        {
            return ForVersion(version.ToString());
        }

        public IFieldContainerSelector ForVersion(string version)
        {
            return ForVersions(version);
        }

        public IFieldContainerSelector ForFirstVersion()
        {
            return ForVersion(FieldContainer.FirstVersionKey);
        }

        public IFieldContainerSelector ForFirstVersion(params string[] languages)
        {
            if (languages == null || languages.Length == 0)
                return ForFirstVersion();

            foreach (var language in languages)
                ForLanguage(language, FieldContainer.FirstVersionKey);

            return this;
        }

        public IFieldContainerSelector ForVersions(params int[] versions)
        {
            if (versions == null)
                return this;

            return ForVersions(versions.Select(version => version.ToString()).ToArray());
        }

        public IFieldContainerSelector ForVersions(params string[] versions)
        {
            if (versions == null || versions.Length == 0)
                return this;

            foreach (var version in versions.Where(version => !string.IsNullOrWhiteSpace(version)))
                globalVersions.Add(version);

            hasGlobalVersions = globalVersions.Count > 0;
            return this;
        }

        public IFieldContainerTransform Latest()
        {
            selectionMode = VersionSelectionMode.Latest;
            return this;
        }

        public IFieldContainerTransform First()
        {
            selectionMode = VersionSelectionMode.First;
            return this;
        }

        public IFieldContainerTransform Published()
        {
            selectionMode = VersionSelectionMode.Published;
            return this;
        }

        public IFieldContainerTransform NormalizeToFirst()
        {
            operations.Add(container => container.NormalizeToFirst());
            return this;
        }

        public IFieldContainerTransform NormalizeToLatest()
        {
            operations.Add(container => container.NormalizeToLatest());
            return this;
        }

        public IFieldContainerTransform NormalizeToVersion(int version, bool exactMatchOnly = false, bool keepPaddedVersions = false)
        {
            var targetVersion = version > 0 ? version : 1;
            operations.Add(container => container.NormalizeToVersion(targetVersion, exactMatchOnly, keepPaddedVersions));
            return this;
        }

        public IFieldContainerTransform NormalizeToPublished()
        {
            operations.Add(container => container.NormalizeToPublished());
            return this;
        }

        public IFieldContainerSelector WithShared()
        {
            includeShared = true;
            return this;
        }

        public IFieldContainerSelector WithoutShared()
        {
            includeShared = false;
            return this;
        }

        public IFieldContainerTransform RenameField(string fieldName, string newName)
        {
            return RenameFields(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [fieldName] = newName
            });
        }

        public IFieldContainerTransform RenameFields(IDictionary<string, string> renameMap)
        {
            if (renameMap == null || renameMap.Count == 0)
                return this;

            var normalizedMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var rename in renameMap)
            {
                if (rename.Key == null)
                    throw new ArgumentException("Rename-map keys cannot be null.", nameof(renameMap));
                if (normalizedMap.ContainsKey(rename.Key))
                    throw new ArgumentException("Rename-map keys must be unique using ordinal case-insensitive comparison.", nameof(renameMap));
                normalizedMap.Add(rename.Key, rename.Value);
            }

            operations.Add(container => RenameFields(container, normalizedMap));
            return this;
        }

        public IFieldContainerTransform MapField(string fieldName, Func<string, string> transform, string language = null, int? version = null)
        {
            if (string.IsNullOrWhiteSpace(fieldName) || transform == null)
                return this;

            operations.Add(container => MapField(container, fieldName, transform, language, version?.ToString()));
            return this;
        }

        public IFieldContainerTransform MapField(string fieldName, Func<string, string> transform, string language = null, string version = null)
        {
            if (string.IsNullOrWhiteSpace(fieldName) || transform == null)
                return this;

            operations.Add(container => MapField(container, fieldName, transform, language, version));
            return this;
        }

        public IFieldContainerTransform ResetField(string fieldName, string language = null, int? version = null)
        {
            return MapField(fieldName, _ => FieldContainer.ResetValue, language, version);
        }

        public IFieldContainerTransform ResetField(string fieldName, string language = null, string version = null)
        {
            return MapField(fieldName, _ => FieldContainer.ResetValue, language, version);
        }

        public IFieldContainerTransform SetShared(string field, string value)
        {
            operations.Add(container => container.SetShared(field, value));
            return this;
        }

        public IFieldContainerTransform SetUnversioned(string lang, string field, string value)
        {
            operations.Add(container => container.SetUnversioned(lang, field, value));
            return this;
        }

        public IFieldContainerTransform SetVersioned(string lang, int version, string field, string value)
        {
            operations.Add(container => container.SetVersioned(lang, version, field, value));
            return this;
        }

        public IFieldContainerTransform SetVersioned(string lang, string version, string field, string value)
        {
            operations.Add(container => container.SetVersioned(lang, version, field, value));
            return this;
        }

        public IFieldContainerTransform SetFirstVersion(string lang, string field, string value)
        {
            operations.Add(container => container.SetFirstVersion(lang, field, value));
            return this;
        }

        public IFieldContainerTransform SetLatestVersion(string lang, string field, string value)
        {
            operations.Add(container => container.SetLatestVersion(lang, field, value));
            return this;
        }

        public IFieldContainerTransform SetPublishedVersion(string lang, string field, string value)
        {
            operations.Add(container => container.SetPublishedVersion(lang, field, value));
            return this;
        }

        public IFieldContainerTransform Compute(Action<FieldContainer> action)
        {
            if (action != null)
                operations.Add(action);

            return this;
        }

        public FieldContainer Build()
        {
            var target = source == null
                ? MaterializeSnapshot()
                : source.Clone();

            if (source != null)
                ApplySelection(target);

            foreach (var operation in operations)
                operation(target);

            return target.Prune();
        }

        private FieldContainer MaterializeSnapshot()
        {
            var target = new FieldContainer();
            if (includeShared && snapshotShared.Count > 0)
                target.Shared = CopyFields(snapshotShared);

            var hasLanguageSelection = languageVersions.Count > 0;
            foreach (var language in snapshotUnversioned)
            {
                if (hasLanguageSelection && !languageVersions.ContainsKey(language.Key))
                    continue;

                if (language.Value == null)
                    throw new InvalidOperationException("Unversioned field maps cannot be null.");

                target.Unversioned ??= new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                target.Unversioned.Add(language.Key, CopyFields(language.Value));
            }

            foreach (var language in snapshotVersioned)
            {
                if (hasLanguageSelection && !languageVersions.ContainsKey(language.Key))
                    continue;
                if (language.Value == null)
                    throw new InvalidOperationException("Versioned language maps cannot be null.");

                var selectedVersions = SelectSnapshotVersions(language.Key, language.Value);
                if (selectedVersions.Count == 0)
                    continue;

                var versions = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var version in selectedVersions)
                {
                    if (version.Value == null)
                        throw new InvalidOperationException("Versioned field maps cannot be null.");
                    versions.Add(version.Key, CopyFields(version.Value));
                }

                target.Versioned ??= new Dictionary<string, Dictionary<string, Dictionary<string, string>>>(StringComparer.OrdinalIgnoreCase);
                target.Versioned.Add(language.Key, versions);
            }

            return target;
        }

        private IReadOnlyList<KeyValuePair<string, IReadOnlyDictionary<string, string>>> SelectSnapshotVersions(
            string language,
            IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> versions)
        {
            var candidates = new List<KeyValuePair<string, IReadOnlyDictionary<string, string>>>();
            languageVersions.TryGetValue(language, out var selectedForLanguage);

            foreach (var version in versions)
            {
                if (selectedForLanguage != null && !selectedForLanguage.Contains(version.Key))
                    continue;
                if (hasGlobalVersions && !globalVersions.Contains(version.Key))
                    continue;
                candidates.Add(version);
            }

            if (selectionMode == VersionSelectionMode.Published)
            {
                if (!publishedVersions.TryGetValue(language, out var publishedVersion))
                    return Array.Empty<KeyValuePair<string, IReadOnlyDictionary<string, string>>>();

                return candidates
                    .Where(version => string.Equals(version.Key, publishedVersion, StringComparison.OrdinalIgnoreCase))
                    .Take(1)
                    .ToList();
            }

            if (selectionMode == VersionSelectionMode.Latest || selectionMode == VersionSelectionMode.First)
            {
                var ordered = candidates
                    .Select(version => new { Version = version, Number = ParseVersionKey(version.Key) })
                    .Where(version => version.Number > int.MinValue)
                    .OrderBy(version => version.Number);
                var selected = selectionMode == VersionSelectionMode.Latest
                    ? ordered.LastOrDefault()
                    : ordered.FirstOrDefault();

                return selected == null
                    ? Array.Empty<KeyValuePair<string, IReadOnlyDictionary<string, string>>>()
                    : new[] { selected.Version };
            }

            return candidates;
        }

        private static Dictionary<string, string> CopyFields(IReadOnlyDictionary<string, string> sourceFields)
        {
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in sourceFields)
            {
                if (field.Key == null)
                    throw new InvalidOperationException("Field names cannot be null.");
                if (fields.ContainsKey(field.Key))
                    throw new InvalidOperationException("Field names must be unique using ordinal case-insensitive comparison.");
                fields.Add(field.Key, field.Value);
            }
            return fields;
        }

        private static IReadOnlyDictionary<string, string> CopyPublishedVersions(IReadOnlyDictionary<string, string> sourceVersions)
        {
            var versions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (sourceVersions == null)
                return versions;

            foreach (var version in sourceVersions)
            {
                if (version.Key == null)
                    throw new InvalidOperationException("Published-version languages cannot be null.");
                if (versions.ContainsKey(version.Key))
                    throw new InvalidOperationException("Published-version languages must be unique using ordinal case-insensitive comparison.");
                versions.Add(version.Key, version.Value);
            }
            return versions;
        }

        private void ApplySelection(FieldContainer target)
        {
            if (!includeShared)
                target.Shared = null;

            var hasLanguageSelection = languageVersions.Count > 0;

            if (target.Unversioned != null)
            {
                foreach (var language in target.Unversioned.Keys.ToList())
                {
                    if (hasLanguageSelection && !languageVersions.ContainsKey(language))
                    {
                        target.Unversioned.Remove(language);
                        continue;
                    }
                }
            }

            if (target.Versioned != null)
            {
                foreach (var language in target.Versioned.Keys.ToList())
                {
                    if (hasLanguageSelection && !languageVersions.ContainsKey(language))
                    {
                        target.Versioned.Remove(language);
                        continue;
                    }

                    var versions = target.Versioned[language];
                    if (versions == null || versions.Count == 0)
                    {
                        target.Versioned.Remove(language);
                        continue;
                    }

                    if (languageVersions.TryGetValue(language, out var selectedVersions) && selectedVersions != null)
                    {
                        versions = versions
                            .Where(version => selectedVersions.Contains(version.Key))
                            .ToDictionary(
                                version => version.Key,
                                version => version.Value,
                                StringComparer.OrdinalIgnoreCase);
                    }

                    if (hasGlobalVersions)
                    {
                        versions = versions
                            .Where(version => globalVersions.Contains(version.Key))
                            .ToDictionary(
                                version => version.Key,
                                version => version.Value,
                                StringComparer.OrdinalIgnoreCase);
                    }

                    versions = selectionMode == VersionSelectionMode.Published
                        ? SelectPublishedVersion(language, versions)
                        : ApplyVersionSelection(versions);

                    if (versions.Count == 0)
                        target.Versioned.Remove(language);
                    else
                        target.Versioned[language] = versions;
                }
            }
        }

        private Dictionary<string, Dictionary<string, string>> ApplyVersionSelection(Dictionary<string, Dictionary<string, string>> versions)
        {
            if (versions == null || versions.Count == 0)
                return versions;

            switch (selectionMode)
            {
                case VersionSelectionMode.None:
                    return versions;
                case VersionSelectionMode.Latest:
                    return SelectVersion(versions, ascending: false);
                case VersionSelectionMode.First:
                    return SelectVersion(versions, ascending: true);
                case VersionSelectionMode.Published:
                    return versions;
                default:
                    return versions;
            }
        }

        private Dictionary<string, Dictionary<string, string>> SelectVersion(Dictionary<string, Dictionary<string, string>> versions, bool ascending)
        {
            var ordered = versions
                .Select(version => new { version.Key, Number = ParseVersionKey(version.Key) })
                .Where(version => version.Number > int.MinValue)
                .OrderBy(version => version.Number)
                .ToList();

            if (!ascending)
                ordered.Reverse();

            var selected = ordered.FirstOrDefault();
            if (selected == null)
                return new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

            var selectedMap = versions.TryGetValue(selected.Key, out var map) ? map : null;
            return selectedMap == null
                ? new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                {
                    [selected.Key] = selectedMap
                };
        }

        private Dictionary<string, Dictionary<string, string>> SelectPublishedVersion(
            string language,
            Dictionary<string, Dictionary<string, string>> versions)
        {
            if (versions == null || versions.Count == 0)
                return versions;

            if (publishedVersions.TryGetValue(language, out var version) &&
                versions.TryGetValue(version, out var fields))
            {
                return new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                {
                    [version] = fields
                };
            }

            return new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        }

        private static void RenameFields(FieldContainer container, IDictionary<string, string> renameMap)
        {
            if (container == null || renameMap == null || renameMap.Count == 0)
                return;

            if (container.Shared != null)
                container.Shared = RenameDictionary(container.Shared, renameMap);

            if (container.Unversioned != null)
            {
                foreach (var language in container.Unversioned.Keys.ToList())
                    container.Unversioned[language] = RenameDictionary(container.Unversioned[language], renameMap);
            }

            if (container.Versioned != null)
            {
                foreach (var language in container.Versioned.Keys.ToList())
                {
                    foreach (var version in container.Versioned[language].Keys.ToList())
                    {
                        container.Versioned[language][version] = RenameDictionary(container.Versioned[language][version], renameMap);
                    }
                }
            }
        }

        private static Dictionary<string, string> RenameDictionary(Dictionary<string, string> values, IDictionary<string, string> renameMap)
        {
            if (values == null || values.Count == 0)
                return values;

            var renamed = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in values)
            {
                var key = renameMap.TryGetValue(pair.Key, out var newName) && !string.IsNullOrWhiteSpace(newName)
                    ? newName
                    : pair.Key;
                renamed[key] = pair.Value;
            }

            return renamed;
        }

        private static void MapField(FieldContainer container, string fieldName, Func<string, string> transform, string language, string version)
        {
            if (container == null || transform == null || string.IsNullOrWhiteSpace(fieldName))
                return;

            if (string.IsNullOrWhiteSpace(language) && string.IsNullOrWhiteSpace(version) && container.Shared != null && container.Shared.TryGetValue(fieldName, out var sharedValue))
                container.Shared[fieldName] = transform(sharedValue);

            if (container.Unversioned != null)
            {
                foreach (var lang in container.Unversioned.Keys.ToList())
                {
                    if (!IsLanguageMatch(language, lang))
                        continue;

                    var map = container.Unversioned[lang];
                    if (map.TryGetValue(fieldName, out var value))
                        map[fieldName] = transform(value);
                }
            }

            if (container.Versioned != null)
            {
                foreach (var lang in container.Versioned.Keys.ToList())
                {
                    if (!IsLanguageMatch(language, lang))
                        continue;

                    foreach (var ver in container.Versioned[lang].Keys.ToList())
                    {
                        if (!IsVersionMatch(version, ver))
                            continue;

                        var map = container.Versioned[lang][ver];
                        if (map.TryGetValue(fieldName, out var value))
                            map[fieldName] = transform(value);
                    }
                }
            }
        }

        private static bool IsLanguageMatch(string requested, string candidate)
        {
            return string.IsNullOrWhiteSpace(requested) || requested.Equals(candidate, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsVersionMatch(string requested, string candidate)
        {
            return string.IsNullOrWhiteSpace(requested) || requested.Equals(candidate, StringComparison.OrdinalIgnoreCase);
        }

        private static int ParseVersionKey(string version)
        {
            if (string.Equals(version, FieldContainer.FirstVersionKey, StringComparison.OrdinalIgnoreCase))
                return 1;

            return int.TryParse(version, out var parsed)
                ? parsed
                : int.MinValue;
        }

    }
}
