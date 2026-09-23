using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;

namespace Nevnet.Sitecore.Migration.Sdk.Instructions
{
    public sealed class FieldContainer
    {
        public const string ResetValue = "[[Reset]]";
        public const string BlobSentinel = "[[Blob]]";
        public const string FirstVersionKey = "First";
        public const string LatestVersionKey = "Latest";
        public const string PublishedVersionKey = "Published";

        // Null until first use → omitted from JSON when null
        [JsonPropertyName("Shared")]
        public Dictionary<string, string> Shared { get; set; }

        [JsonPropertyName("Unversioned")]
        public Dictionary<string, Dictionary<string, string>> Unversioned { get; set; }

        [JsonPropertyName("Versioned")]
        public Dictionary<string, Dictionary<string, Dictionary<string, string>>> Versioned { get; set; }

        [JsonIgnore]
        public bool IsEmpty => (Shared == null || Shared.Count == 0)
            && (Unversioned == null || Unversioned.All(language => language.Value == null || language.Value.Count == 0))
            && (Versioned == null || Versioned.All(language => language.Value == null || language.Value.All(version => version.Value == null || version.Value.Count == 0)));

        public IFieldContainerSelector Project()
        {
            return new FieldContainerBuilder(this);
        }

        public FieldContainer Clone()
        {
            ValidateStructure();
            return new FieldContainer
            {
                Shared = Shared is null
                    ? null
                    : new Dictionary<string, string>(Shared, StringComparer.OrdinalIgnoreCase),
                Unversioned = Unversioned is null
                    ? null
                    : Unversioned.ToDictionary(
                        lang => lang.Key,
                        lang => new Dictionary<string, string>(lang.Value, StringComparer.OrdinalIgnoreCase),
                        StringComparer.OrdinalIgnoreCase),
                Versioned = Versioned is null
                    ? null
                    : Versioned.ToDictionary(
                        lang => lang.Key,
                        lang => lang.Value.ToDictionary(
                            version => version.Key,
                            version => new Dictionary<string, string>(version.Value, StringComparer.OrdinalIgnoreCase),
                            StringComparer.OrdinalIgnoreCase),
                        StringComparer.OrdinalIgnoreCase)
            };
        }

        // ---- add/set helpers (allocate lazily) ----
        public FieldContainer SetShared(string field, string value)
        {
            RequireAddress(field, nameof(field));
            if (value == null)
                return this;

            (Shared ??= new(StringComparer.OrdinalIgnoreCase))[field] = value;
            return this;
        }

        public FieldContainer SetUnversioned(string lang, string field, string value)
        {
            RequireAddress(lang, nameof(lang));
            RequireAddress(field, nameof(field));
            if (value == null)
                return this;

            Unversioned ??= new(StringComparer.OrdinalIgnoreCase);
            var map = Unversioned.TryGetValue(lang, out var m)
                ? m : (Unversioned[lang] = new(StringComparer.OrdinalIgnoreCase));
            map[field] = value;
            return this;
        }

        public FieldContainer SetUnversioned(string field, string value)
        {
            RequireAddress(field, nameof(field));
            if (value == null)
                return this;
            if (Unversioned == null)
                return this;

            foreach (var lang in Unversioned)
                lang.Value[field] = value;

            return this;
        }

        public FieldContainer SetVersioned(string lang, int version, string field, string value)
        {
            if (version <= 0)
                throw new ArgumentOutOfRangeException(nameof(version), "A positive version is required.");
            return SetVersioned(lang, version.ToString(CultureInfo.InvariantCulture), field, value);
        }

        public FieldContainer SetVersioned(string lang, string version, string field, string value)
        {
            RequireAddress(lang, nameof(lang));
            RequireAddress(version, nameof(version));
            RequireAddress(field, nameof(field));
            if (value == null)
                return this;

            Versioned ??= new(StringComparer.OrdinalIgnoreCase);
            var versions = Versioned.TryGetValue(lang, out var vv)
                ? vv : (Versioned[lang] = new(StringComparer.OrdinalIgnoreCase));
            var map = versions.TryGetValue(version, out var m)
                ? m : (versions[version] = new(StringComparer.OrdinalIgnoreCase));
            map[field] = value;
            return this;
        }

        public FieldContainer SetVersioned(string field, string value)
        {
            RequireAddress(field, nameof(field));
            if (value == null)
                return this;
            if (Versioned == null)
                return this;

            foreach (var lang in Versioned)
                foreach (var ver in lang.Value)
                    ver.Value[field] = value;

            return this;
        }

        public FieldContainer Compute(Action<FieldContainer> action)
        {
            action?.Invoke(this);

            return this;
        }

        public FieldContainer EnsureLanguage(string lang)
        {
            RequireAddress(lang, nameof(lang));
            Unversioned ??= new(StringComparer.OrdinalIgnoreCase);
            var map = Unversioned.TryGetValue(lang, out var m)
                ? m : (Unversioned[lang] = new(StringComparer.OrdinalIgnoreCase));
            return this;
        }

        public FieldContainer EnsureVersion(string lang, int version)
        {
            if (version <= 0)
                throw new ArgumentOutOfRangeException(nameof(version), "A positive version is required.");
            return EnsureVersion(lang, version.ToString(CultureInfo.InvariantCulture));
        }

        public FieldContainer EnsureVersion(string lang, string version)
        {
            RequireAddress(lang, nameof(lang));
            RequireAddress(version, nameof(version));
            Versioned ??= new(StringComparer.OrdinalIgnoreCase);
            var versions = Versioned.TryGetValue(lang, out var vv)
                ? vv : (Versioned[lang] = new(StringComparer.OrdinalIgnoreCase));
            var map = versions.TryGetValue(version, out var m)
                ? m : (versions[version] = new(StringComparer.OrdinalIgnoreCase));
            return this;
        }

        public FieldContainer EnsureFirstVersion(string lang)
        {
            return EnsureVersion(lang, FirstVersionKey);
        }

        public FieldContainer SetFirstVersion(string lang, string field, string value)
        {
            return SetVersioned(lang, FirstVersionKey, field, value);
        }

        public FieldContainer SetLatestVersion(string lang, string field, string value)
        {
            return SetVersioned(lang, LatestVersionKey, field, value);
        }

        public FieldContainer SetPublishedVersion(string lang, string field, string value)
        {
            return SetVersioned(lang, PublishedVersionKey, field, value);
        }

        public FieldContainer ResetShared(string field) => SetShared(field, ResetValue);
        public FieldContainer ResetUnversioned(string lang, string field) => SetUnversioned(lang, field, ResetValue);
        public FieldContainer ResetVersioned(string lang, int version, string field) => SetVersioned(lang, version, field, ResetValue);
        public FieldContainer ResetVersioned(string lang, string version, string field) => SetVersioned(lang, version, field, ResetValue);
        public FieldContainer ResetFirstVersion(string lang, string field) => SetFirstVersion(lang, field, ResetValue);
        public FieldContainer ResetLatestVersion(string lang, string field) => SetLatestVersion(lang, field, ResetValue);
        public FieldContainer ResetPublishedVersion(string lang, string field) => SetPublishedVersion(lang, field, ResetValue);

        public FieldContainer RemoveShared(string field)
        {
            RequireAddress(field, nameof(field));
            Shared?.Remove(field);
            return Prune();
        }

        public FieldContainer RemoveUnversioned(string lang, string field)
        {
            RequireAddress(lang, nameof(lang));
            RequireAddress(field, nameof(field));
            if (Unversioned != null && Unversioned.TryGetValue(lang, out var fields))
                fields?.Remove(field);
            return Prune();
        }

        public FieldContainer RemoveVersioned(string lang, int version, string field)
        {
            if (version <= 0)
                throw new ArgumentOutOfRangeException(nameof(version), "A positive version is required.");
            return RemoveVersioned(lang, version.ToString(CultureInfo.InvariantCulture), field);
        }

        public FieldContainer RemoveVersioned(string lang, string version, string field)
        {
            RequireAddress(lang, nameof(lang));
            RequireAddress(version, nameof(version));
            RequireAddress(field, nameof(field));
            if (Versioned != null && Versioned.TryGetValue(lang, out var versions) && versions != null && versions.TryGetValue(version, out var fields))
                fields?.Remove(field);
            return Prune();
        }

        public FieldContainer RemoveFirstVersion(string lang, string field) => RemoveVersioned(lang, FirstVersionKey, field);
        public FieldContainer RemoveLatestVersion(string lang, string field) => RemoveVersioned(lang, LatestVersionKey, field);
        public FieldContainer RemovePublishedVersion(string lang, string field) => RemoveVersioned(lang, PublishedVersionKey, field);

        public FieldContainer ResetRenderings()
        {
            SetShared("__Renderings", ResetValue);

            if(Versioned != null)
                foreach (var lang in Versioned)
                    if (lang.Value != null)
                        foreach (var ver in lang.Value)
                            SetVersioned(lang.Key, ver.Key, "__Final Renderings", ResetValue);

            return this;
        }

        // ---- optional getters (safe when null) ----
        public bool TryGetShared(string field, out string value)
        {
            value = default!; // or "" if you prefer
            return Shared is not null
                && Shared.TryGetValue(field, out value);
        }

        public bool TryGetUnversioned(string lang, string field, out string value)
        {
            value = default!;
            return Unversioned is not null
                && Unversioned.TryGetValue(lang, out var map)
                && map.TryGetValue(field, out value);
        }

        public bool TryGetVersioned(string lang, int version, string field, out string value)
        {
            return TryGetVersioned(lang, version.ToString(CultureInfo.InvariantCulture), field, out value);
        }

        public bool TryGetVersioned(string lang, string version, string field, out string value)
        {
            value = default!;
            return Versioned is not null
                && Versioned.TryGetValue(lang, out var versions)
                && versions.TryGetValue(version, out var map)
                && map.TryGetValue(field, out value);
        }

        public string GetShared(string field, string defaultValue = null)
        {
            return TryGetShared(field, out var value) ? value : defaultValue;
        }

        public string GetUnversioned(string lang, string field, string defaultValue = null)
        {
            return TryGetUnversioned(lang, field, out var value) ? value : defaultValue;
        }

        public string GetVersioned(string lang, int version, string field, string defaultValue = null)
        {
            return GetVersioned(lang, version.ToString(CultureInfo.InvariantCulture), field, defaultValue);
        }

        public string GetVersioned(string lang, string version, string field, string defaultValue = null)
        {
            return TryGetVersioned(lang, version, field, out var value) ? value : defaultValue;
        }

        public string GetLatestVersion(string lang, string field, string defaultValue = null)
        {
            RequireAddress(lang, nameof(lang));
            RequireAddress(field, nameof(field));
            if (Versioned == null || !Versioned.TryGetValue(lang, out var versions) || versions == null)
                return defaultValue;

            var latest = versions
                .Select(pair => new { Pair = pair, Number = ParseNumericVersion(pair.Key) })
                .Where(candidate => candidate.Number.HasValue)
                .OrderByDescending(candidate => candidate.Number.Value)
                .FirstOrDefault();

            return latest != null && latest.Pair.Value != null && latest.Pair.Value.TryGetValue(field, out var value)
                ? value
                : defaultValue;
        }

        public string GetValue(string fieldName, string language = null, int? version = null, string defaultValue = null)
        {
            if (string.IsNullOrWhiteSpace(fieldName))
                return defaultValue;

            if (TryGetShared(fieldName, out var sharedValue))
                return sharedValue;

            if (string.IsNullOrWhiteSpace(language))
                return defaultValue;

            if (version.HasValue)
                return TryGetVersioned(language, version.Value, fieldName, out var versionedValue)
                    ? versionedValue
                    : defaultValue;

            if (TryGetUnversioned(language, fieldName, out var unversionedValue))
                return unversionedValue;

            return GetLatestVersion(language, fieldName, defaultValue);
        }

        // ---- prune empty nodes so they serialize as null/omitted ----
        public FieldContainer Prune()
        {
            if (Shared is { Count: 0 }) Shared = null;

            if (Unversioned is not null)
            {
                foreach (var k in new List<string>(Unversioned.Keys))
                    if (Unversioned[k].Count == 0) Unversioned.Remove(k);
                if (Unversioned.Count == 0) Unversioned = null;
            }

            if (Versioned is not null)
            {
                foreach (var lang in new List<string>(Versioned.Keys))
                {
                    var versions = Versioned[lang];
                    foreach (var v in new List<string>(versions.Keys))
                        if (versions[v].Count == 0) versions.Remove(v);

                    if (versions.Count == 0) Versioned.Remove(lang);
                }
                if (Versioned.Count == 0) Versioned = null;
            }

            return this;
        }

        internal FieldContainer Latest()
        {
            if (Versioned is null)
                return this;

            foreach (var lang in Versioned.Keys.ToList())
            {
                var versions = Versioned[lang];
                if (versions is null || versions.Count == 0)
                {
                    Versioned.Remove(lang);
                    continue;
                }

                var numericVersions = versions
                    .Select(v => new { Key = v.Key, Number = ParseVersionKey(v.Key) })
                    .Where(v => v.Number > int.MinValue)
                    .ToList();

                if (numericVersions.Count == 0)
                    continue;

                var latest = numericVersions.OrderByDescending(v => v.Number).First();
                var latestMap = versions.TryGetValue(latest.Key, out var map) ? map : null;
                if (latestMap is null || latestMap.Count == 0)
                {
                    Versioned.Remove(lang);
                    continue;
                }

                Versioned[lang] = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                {
                    [latest.Key] = latestMap
                };
            }

            Prune();
            return this;
        }

        internal FieldContainer NormalizeToFirst()
        {
            return NormalizeToVersionKey(FirstVersionKey);
        }

        internal FieldContainer NormalizeToLatest()
        {
            return NormalizeToVersionKey(LatestVersionKey);
        }

        internal FieldContainer NormalizeToPublished()
        {
            return NormalizeToVersionKey(PublishedVersionKey);
        }

        internal FieldContainer NormalizeToVersion(int version, bool exactMatchOnly = false, bool keepPaddedVersions = false)
        {
            var targetVersion = version > 0
                ? version.ToString(CultureInfo.InvariantCulture)
                : "1";

            return NormalizeToVersionKey(targetVersion, emitNumericMetadata: true, exactMatchOnly: exactMatchOnly, keepPaddedVersions: keepPaddedVersions);
        }

        private FieldContainer NormalizeToVersionKey(string targetVersion, bool emitNumericMetadata = false, bool exactMatchOnly = false, bool keepPaddedVersions = false)
        {
            if (Versioned is null)
                return this;

            foreach (var lang in Versioned.Keys.ToList())
            {
                var versions = Versioned[lang];
                if (versions is null || versions.Count == 0)
                {
                    Versioned.Remove(lang);
                    continue;
                }

                if (versions.Count != 1)
                    throw new InvalidOperationException("NormalizeToFirst(), NormalizeToLatest(), NormalizeToPublished(), and NormalizeToVersion(int, bool, bool) require each language to contain exactly one version. Call Latest(), First(), or Published() first.");

                var retained = versions.First();
                var retainedFields = retained.Value is null
                    ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, string>(retained.Value, StringComparer.OrdinalIgnoreCase);

                if (emitNumericMetadata)
                {
                    retainedFields["__TargetExactMatchOnly"] = exactMatchOnly ? "true" : "false";
                    retainedFields["__KeepPaddedVersions"] = keepPaddedVersions ? "true" : "false";
                }

                if (!string.Equals(retained.Key, targetVersion, StringComparison.OrdinalIgnoreCase))
                {
                    retainedFields["__SrcLang"] = lang;
                    retainedFields["__SrcVer"] = retained.Key;
                }

                Versioned[lang] = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
                {
                    [targetVersion] = retainedFields
                };
            }

            Prune();
            return this;
        }

        public FieldContainer Clear()
        {
            Shared?.Clear();
            if(Unversioned is not null)
                foreach (var lang in Unversioned.Values)
                    lang?.Clear();
            if (Versioned is not null)
                foreach (var lang in Versioned.Values)
                    foreach (var ver in lang.Values)
                        ver?.Clear();

            return this;
        }

        private static int ParseVersionKey(string version)
        {
            if (string.Equals(version, FirstVersionKey, StringComparison.OrdinalIgnoreCase))
                return 1;

            if (string.Equals(version, PublishedVersionKey, StringComparison.OrdinalIgnoreCase))
                return int.MaxValue - 1;

            if (string.Equals(version, LatestVersionKey, StringComparison.OrdinalIgnoreCase))
                return int.MaxValue;

            return int.TryParse(version, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : int.MinValue;
        }

        private void ValidateStructure()
        {
            if (Unversioned != null && Unversioned.Any(pair => pair.Value == null))
                throw new InvalidOperationException("Unversioned field maps cannot be null.");
            if (Versioned != null && Versioned.Any(language => language.Value == null || language.Value.Any(version => version.Value == null)))
                throw new InvalidOperationException("Versioned field maps cannot be null.");
        }

        private static int? ParseNumericVersion(string version)
        {
            return int.TryParse(version, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0
                ? parsed
                : (int?)null;
        }

        private static void RequireAddress(string value, string parameterName)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("A non-blank field address is required.", parameterName);
        }
    }
}
