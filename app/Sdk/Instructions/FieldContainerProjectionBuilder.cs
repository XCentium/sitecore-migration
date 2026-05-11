using System;
using System.Collections.Generic;
using System.Linq;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Sdk.Instructions
{
    public sealed class FieldContainerBuilder : IFieldContainerSelector, IFieldContainerTransform
    {
        private const string WorkflowStateField = "__Workflow state";
        private const string NeverPublishField = "__Never publish";
        private enum VersionSelectionMode
        {
            None,
            Latest,
            First,
            Published
        }

        private readonly FieldContainer source;
        private readonly Dictionary<string, HashSet<string>> languageVersions = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> globalVersions = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<Action<FieldContainer>> operations = new();
        private bool includeShared = true;
        private VersionSelectionMode selectionMode;
        private IPathContext publishedContext;
        private bool hasGlobalVersions;

        public FieldContainerBuilder(FieldContainer source)
        {
            this.source = source?.Clone() ?? new FieldContainer();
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

        public IFieldContainerTransform Published(IPathContext context)
        {
            publishedContext = context;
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

            operations.Add(container => RenameFields(container, renameMap));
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

        public IFieldContainerTransform Compute(Action<FieldContainer> action)
        {
            if (action != null)
                operations.Add(action);

            return this;
        }

        public FieldContainer Build()
        {
            if (selectionMode == VersionSelectionMode.Published && publishedContext == null)
                throw new InvalidOperationException("Published selection requires Published(context).");

            var target = source.Clone();
            ApplySelection(target, publishedContext);

            foreach (var operation in operations)
                operation(target);

            return target.Prune();
        }

        private void ApplySelection(FieldContainer target, IPathContext context)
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
                        ? SelectPublishedVersion(context, versions)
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

        private Dictionary<string, Dictionary<string, string>> SelectPublishedVersion(IPathContext context, Dictionary<string, Dictionary<string, string>> versions)
        {
            if (versions == null || versions.Count == 0)
                return versions;

            var orderedVersions = versions
                .Select(version => new { version.Key, Number = ParseVersionKey(version.Key), Fields = version.Value })
                .Where(version => version.Number > int.MinValue)
                .OrderByDescending(version => version.Number)
                .ToList();

            foreach (var version in orderedVersions)
            {
                if (IsPublishedVersion(context, version.Key, version.Fields))
                {
                    return new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                    {
                        [version.Key] = version.Fields
                    };
                }
            }

            return new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        }

        private bool IsPublishedVersion(IPathContext context, string version, Dictionary<string, string> versionFields)
        {
            if (versionFields == null || versionFields.Count == 0)
                return false;

            if (versionFields.TryGetValue(NeverPublishField, out var neverPublish) && IsTruthy(neverPublish))
                return false;

            if (!versionFields.TryGetValue(WorkflowStateField, out var workflowState) || string.IsNullOrWhiteSpace(workflowState))
                return true;

            if (context?.SourceItem?.Repository == null)
                return false;

            if (!Guid.TryParse(workflowState.Trim('{', '}', '"', '\''), out var stateId))
                return false;

            if (!context.SourceItem.Repository.TryGetFinalState(stateId, out var isFinal))
            {
                var itemPath = context?.Path ?? context?.SourceItem?.Path ?? string.Empty;
                throw new InvalidOperationException($"Published selection requires workflow state '{workflowState}' to exist in the source index for item '{itemPath}' version '{version}'.");
            }

            return isFinal;
        }

        private static bool IsTruthy(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return false;

            return value.Equals("1", StringComparison.OrdinalIgnoreCase)
                || value.Equals("true", StringComparison.OrdinalIgnoreCase)
                || value.Equals("yes", StringComparison.OrdinalIgnoreCase)
                || value.Equals("on", StringComparison.OrdinalIgnoreCase);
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
