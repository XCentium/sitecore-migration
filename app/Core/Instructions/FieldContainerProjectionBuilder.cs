using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Nevnet.Sitecore.Migration.Instructions
{
    public sealed class FieldContainerProjectionBuilder
    {
        private readonly FieldContainer source;
        private readonly Dictionary<string, HashSet<string>> languageVersions = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> globalVersions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Action<FieldContainer>> operations = new List<Action<FieldContainer>>();
        private bool includeShared = true;
        private bool latestOnly;
        private bool hasGlobalVersions;

        internal FieldContainerProjectionBuilder(FieldContainer source)
        {
            this.source = source?.Clone() ?? new FieldContainer();
        }

        public FieldContainerProjectionBuilder ForLanguage(string language, params int[] versions)
        {
            if (versions == null)
                return ForLanguage(language, (string[])null);

            return ForLanguage(language, versions.Select(version => version.ToString()).ToArray());
        }

        public FieldContainerProjectionBuilder ForLanguage(string language, params string[] versions)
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

        public FieldContainerProjectionBuilder ForLanguages(params string[] languages)
        {
            if (languages == null)
                return this;

            foreach (var language in languages)
                ForLanguage(language, (string[])null);

            return this;
        }

        public FieldContainerProjectionBuilder ForVersion(int version)
        {
            return ForVersion(version.ToString());
        }

        public FieldContainerProjectionBuilder ForVersion(string version)
        {
            return ForVersions(version);
        }

        public FieldContainerProjectionBuilder ForFirstVersion()
        {
            return ForVersion(FieldContainer.FirstVersionKey);
        }

        public FieldContainerProjectionBuilder ForFirstVersion(params string[] languages)
        {
            if (languages == null || languages.Length == 0)
                return ForFirstVersion();

            foreach (var language in languages)
                ForLanguage(language, FieldContainer.FirstVersionKey);

            return this;
        }

        public FieldContainerProjectionBuilder ForVersions(params int[] versions)
        {
            if (versions == null)
                return this;

            return ForVersions(versions.Select(version => version.ToString()).ToArray());
        }

        public FieldContainerProjectionBuilder ForVersions(params string[] versions)
        {
            if (versions == null || versions.Length == 0)
                return this;

            foreach (var version in versions.Where(version => !string.IsNullOrWhiteSpace(version)))
                globalVersions.Add(version);

            hasGlobalVersions = globalVersions.Count > 0;
            return this;
        }

        public FieldContainerProjectionBuilder OnlyLatest()
        {
            latestOnly = true;
            return this;
        }

        public FieldContainerProjectionBuilder WithShared()
        {
            includeShared = true;
            return this;
        }

        public FieldContainerProjectionBuilder WithoutShared()
        {
            includeShared = false;
            return this;
        }

        public FieldContainerProjectionBuilder RenameField(string fieldName, string newName)
        {
            return RenameFields(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [fieldName] = newName
            });
        }

        public FieldContainerProjectionBuilder RenameFields(IDictionary<string, string> renameMap)
        {
            if (renameMap == null || renameMap.Count == 0)
                return this;

            operations.Add(container => RenameFields(container, renameMap));
            return this;
        }

        public FieldContainerProjectionBuilder WithDownloadHost(string downloadHost)
        {
            var normalized = NormalizeDownloadHost(downloadHost);
            if (string.IsNullOrWhiteSpace(normalized))
                return this;

            operations.Add(container => ApplyDownloadHost(container, normalized));
            return this;
        }

        public FieldContainerProjectionBuilder MapField(string fieldName, Func<string, string> transform, string language = null, int? version = null)
        {
            if (string.IsNullOrWhiteSpace(fieldName) || transform == null)
                return this;

            operations.Add(container => MapField(container, fieldName, transform, language, version?.ToString()));
            return this;
        }

        public FieldContainerProjectionBuilder MapField(string fieldName, Func<string, string> transform, string language = null, string version = null)
        {
            if (string.IsNullOrWhiteSpace(fieldName) || transform == null)
                return this;

            operations.Add(container => MapField(container, fieldName, transform, language, version));
            return this;
        }

        public FieldContainerProjectionBuilder ResetField(string fieldName, string language = null, int? version = null)
        {
            return MapField(fieldName, _ => FieldContainer.ResetValue, language, version);
        }

        public FieldContainerProjectionBuilder ResetField(string fieldName, string language = null, string version = null)
        {
            return MapField(fieldName, _ => FieldContainer.ResetValue, language, version);
        }

        public FieldContainerProjectionBuilder SetShared(string field, string value)
        {
            operations.Add(container => container.SetShared(field, value));
            return this;
        }

        public FieldContainerProjectionBuilder SetUnversioned(string lang, string field, string value)
        {
            operations.Add(container => container.SetUnversioned(lang, field, value));
            return this;
        }

        public FieldContainerProjectionBuilder SetVersioned(string lang, int version, string field, string value)
        {
            operations.Add(container => container.SetVersioned(lang, version, field, value));
            return this;
        }

        public FieldContainerProjectionBuilder SetVersioned(string lang, string version, string field, string value)
        {
            operations.Add(container => container.SetVersioned(lang, version, field, value));
            return this;
        }

        public FieldContainerProjectionBuilder SetFirstVersion(string lang, string field, string value)
        {
            operations.Add(container => container.SetFirstVersion(lang, field, value));
            return this;
        }

        public FieldContainerProjectionBuilder Compute(Action<FieldContainer> action)
        {
            if (action != null)
                operations.Add(action);

            return this;
        }

        public FieldContainer Build()
        {
            var target = source.Clone();
            ApplySelection(target);

            foreach (var operation in operations)
                operation(target);

            return target.Prune();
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

                    if (latestOnly && versions.Count > 0)
                    {
                        var latest = versions
                            .Select(version => new { version.Key, Number = ParseVersionKey(version.Key) })
                            .OrderByDescending(version => version.Number)
                            .FirstOrDefault();

                        if (latest != null)
                        {
                            var latestMap = versions.TryGetValue(latest.Key, out var map) ? map : null;
                            versions = latestMap == null
                                ? new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                                : new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                                {
                                    [latest.Key] = latestMap
                                };
                        }
                    }

                    if (versions.Count == 0)
                        target.Versioned.Remove(language);
                    else
                        target.Versioned[language] = versions;
                }
            }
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

        private static void ApplyDownloadHost(FieldContainer container, string downloadHost)
        {
            if (container == null || string.IsNullOrWhiteSpace(downloadHost))
                return;

            if (container.Shared != null)
            {
                foreach (var key in container.Shared.Keys.ToList())
                    container.Shared[key] = RewriteDownloadHost(container.Shared[key], downloadHost);
            }

            if (container.Unversioned != null)
            {
                foreach (var lang in container.Unversioned.Keys.ToList())
                {
                    foreach (var field in container.Unversioned[lang].Keys.ToList())
                        container.Unversioned[lang][field] = RewriteDownloadHost(container.Unversioned[lang][field], downloadHost);
                }
            }

            if (container.Versioned != null)
            {
                foreach (var lang in container.Versioned.Keys.ToList())
                {
                    foreach (var version in container.Versioned[lang].Keys.ToList())
                    {
                        foreach (var field in container.Versioned[lang][version].Keys.ToList())
                            container.Versioned[lang][version][field] = RewriteDownloadHost(container.Versioned[lang][version][field], downloadHost);
                    }
                }
            }
        }

        private static string RewriteDownloadHost(string value, string downloadHost)
        {
            if (string.IsNullOrWhiteSpace(value))
                return value;

            if (Uri.TryCreate(value, UriKind.Absolute, out _))
                return value;

            if (IsMediaPath(value))
                return $"{downloadHost.TrimEnd('/')}/{value.TrimStart('~', '/')}";

            return RewriteEmbeddedMediaUrls(value, downloadHost);
        }

        private static bool IsMediaPath(string value)
        {
            var normalized = value.Trim();
            return normalized.StartsWith("~/", StringComparison.OrdinalIgnoreCase)
                || normalized.StartsWith("/-/media/", StringComparison.OrdinalIgnoreCase)
                || normalized.StartsWith("/media/", StringComparison.OrdinalIgnoreCase)
                || normalized.IndexOf("/-/media/", StringComparison.OrdinalIgnoreCase) >= 0
                || normalized.IndexOf("/media/", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string RewriteEmbeddedMediaUrls(string value, string downloadHost)
        {
            if (string.IsNullOrWhiteSpace(value) || string.IsNullOrWhiteSpace(downloadHost))
                return value;

            if (value.IndexOf('<') < 0 || value.IndexOf('>') < 0)
                return value;

            return EmbeddedMediaUrlPattern.Replace(value, match =>
            {
                var url = match.Groups["url"].Value;
                if (!IsMediaPath(url) || Uri.TryCreate(url, UriKind.Absolute, out _))
                    return match.Value;

                var rewritten = $"{downloadHost.TrimEnd('/')}/{url.TrimStart('~', '/')}";
                return $"{match.Groups["attr"].Value}={match.Groups["quote"].Value}{rewritten}{match.Groups["quote"].Value}";
            });
        }

        private static string NormalizeDownloadHost(string downloadHost)
        {
            if (string.IsNullOrWhiteSpace(downloadHost))
                return null;

            var trimmed = downloadHost.Trim().TrimEnd('/');
            if (Uri.TryCreate(trimmed, UriKind.Absolute, out _))
                return trimmed;

            if (trimmed.Contains("://"))
                return trimmed;

            return $"https://{trimmed.TrimStart('/')}";
        }

        private static readonly Regex EmbeddedMediaUrlPattern = new Regex(
            @"(?<attr>\b(?:src|href|mediaurl))=(?<quote>[""'])(?<url>[^""']+)\k<quote>",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
    }
}
