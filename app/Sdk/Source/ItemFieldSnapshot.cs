using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using Nevnet.Sitecore.Migration.Sdk.Instructions;

namespace Nevnet.Sitecore.Migration.Sdk.Source
{
    public sealed class ItemFieldSnapshot : IItemFields
    {
        private static readonly IReadOnlyDictionary<string, string> EmptyFields =
            ReadOnly(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

        private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> EmptyUnversioned =
            ReadOnly(new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase));

        private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> EmptyVersioned =
            ReadOnly(new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>>(StringComparer.OrdinalIgnoreCase));

        private static readonly IReadOnlyDictionary<string, string> EmptyPublishedVersions =
            ReadOnly(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

        private ItemFieldSnapshot(FieldContainer container, IReadOnlyDictionary<string, string> publishedVersions)
        {
            if (container == null)
                container = new FieldContainer();

            Shared = CopyFields(container.Shared, "Shared");
            Unversioned = CopyUnversioned(container.Unversioned);
            Versioned = CopyVersioned(container.Versioned);
            PublishedVersions = CopyFields(publishedVersions, "PublishedVersions");
        }

        public IReadOnlyDictionary<string, string> Shared { get; }
        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Unversioned { get; }
        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> Versioned { get; }
        public IReadOnlyDictionary<string, string> PublishedVersions { get; }
        public string this[string fieldName] => GetValue(fieldName);

        public static ItemFieldSnapshot Empty { get; } = new ItemFieldSnapshot(null, null);

        public static ItemFieldSnapshot FromContainer(FieldContainer container)
        {
            return new ItemFieldSnapshot(container, null);
        }

        public static ItemFieldSnapshot FromContainer(
            FieldContainer container,
            IReadOnlyDictionary<string, string> publishedVersions)
        {
            return new ItemFieldSnapshot(container, publishedVersions);
        }

        public IReadOnlyDictionary<string, string> ForLanguage(string language)
        {
            if (string.IsNullOrWhiteSpace(language))
                return EmptyFields;

            return Unversioned.TryGetValue(language, out var fields) ? fields : EmptyFields;
        }

        public IReadOnlyDictionary<string, string> ForVersion(string language, int version)
        {
            return ForVersion(language, version.ToString(CultureInfo.InvariantCulture));
        }

        public IReadOnlyDictionary<string, string> ForVersion(string language, string version)
        {
            if (string.IsNullOrWhiteSpace(language) || string.IsNullOrWhiteSpace(version))
                return EmptyFields;

            return Versioned.TryGetValue(language, out var versions) && versions.TryGetValue(version, out var fields)
                ? fields
                : EmptyFields;
        }

        public bool TryGetShared(string field, out string value)
        {
            value = default;
            return !string.IsNullOrWhiteSpace(field) && Shared.TryGetValue(field, out value);
        }

        public bool TryGetUnversioned(string language, string field, out string value)
        {
            value = default;
            return !string.IsNullOrWhiteSpace(language) &&
                !string.IsNullOrWhiteSpace(field) &&
                Unversioned.TryGetValue(language, out var fields) &&
                fields.TryGetValue(field, out value);
        }

        public bool TryGetVersioned(string language, int version, string field, out string value)
        {
            return TryGetVersioned(language, version.ToString(CultureInfo.InvariantCulture), field, out value);
        }

        public bool TryGetVersioned(string language, string version, string field, out string value)
        {
            value = default;
            return !string.IsNullOrWhiteSpace(language) &&
                !string.IsNullOrWhiteSpace(version) &&
                !string.IsNullOrWhiteSpace(field) &&
                Versioned.TryGetValue(language, out var versions) &&
                versions.TryGetValue(version, out var fields) &&
                fields.TryGetValue(field, out value);
        }

        public string GetShared(string field, string defaultValue = null)
        {
            return TryGetShared(field, out var value) ? value : defaultValue;
        }

        public string GetUnversioned(string language, string field, string defaultValue = null)
        {
            return TryGetUnversioned(language, field, out var value) ? value : defaultValue;
        }

        public string GetVersioned(string language, int version, string field, string defaultValue = null)
        {
            return GetVersioned(language, version.ToString(CultureInfo.InvariantCulture), field, defaultValue);
        }

        public string GetVersioned(string language, string version, string field, string defaultValue = null)
        {
            return TryGetVersioned(language, version, field, out var value) ? value : defaultValue;
        }

        public string GetLatestVersion(string language, string field, string defaultValue = null)
        {
            if (string.IsNullOrWhiteSpace(language) || string.IsNullOrWhiteSpace(field))
                return defaultValue;
            if (!Versioned.TryGetValue(language, out var versions))
                return defaultValue;

            var latestVersion = int.MinValue;
            IReadOnlyDictionary<string, string> latestFields = null;
            foreach (var version in versions)
            {
                var number = ParseNumericVersion(version.Key);
                if (!number.HasValue || number.Value <= latestVersion)
                    continue;

                latestVersion = number.Value;
                latestFields = version.Value;
            }

            return latestFields != null && latestFields.TryGetValue(field, out var latestValue)
                ? latestValue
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

        public IFieldContainerSelector Project()
        {
            return new FieldContainerBuilder(Shared, Unversioned, Versioned, PublishedVersions);
        }

        public FieldContainer ToFieldContainer()
        {
            var result = new FieldContainer();

            if (Shared.Count > 0)
                result.Shared = CopyMutableFields(Shared);

            if (Unversioned.Count > 0)
            {
                result.Unversioned = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var language in Unversioned)
                    result.Unversioned.Add(language.Key, CopyMutableFields(language.Value));
            }

            if (Versioned.Count > 0)
            {
                result.Versioned = new Dictionary<string, Dictionary<string, Dictionary<string, string>>>(StringComparer.OrdinalIgnoreCase);
                foreach (var language in Versioned)
                {
                    var versions = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                    foreach (var version in language.Value)
                        versions.Add(version.Key, CopyMutableFields(version.Value));
                    result.Versioned.Add(language.Key, versions);
                }
            }

            return result;
        }

        private static IReadOnlyDictionary<string, string> CopyFields(
            IEnumerable<KeyValuePair<string, string>> source,
            string scope)
        {
            if (source == null)
                return scope == "PublishedVersions" ? EmptyPublishedVersions : EmptyFields;

            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in source)
                AddNormalized(fields, field.Key, field.Value, scope);
            return ReadOnly(fields);
        }

        private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> CopyUnversioned(
            IDictionary<string, Dictionary<string, string>> source)
        {
            if (source == null)
                return EmptyUnversioned;

            var languages = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var language in source)
            {
                if (language.Value == null)
                    throw new InvalidOperationException("Unversioned field maps cannot be null.");

                AddNormalized(languages, language.Key, CopyFields(language.Value, "Unversioned"), "Unversioned languages");
            }

            return ReadOnly(languages);
        }

        private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> CopyVersioned(
            IDictionary<string, Dictionary<string, Dictionary<string, string>>> source)
        {
            if (source == null)
                return EmptyVersioned;

            var languages = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>>(StringComparer.OrdinalIgnoreCase);
            foreach (var language in source)
            {
                if (language.Value == null)
                    throw new InvalidOperationException("Versioned language maps cannot be null.");

                var versions = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var version in language.Value)
                {
                    if (version.Value == null)
                        throw new InvalidOperationException("Versioned field maps cannot be null.");

                    AddNormalized(versions, version.Key, CopyFields(version.Value, "Versioned"), "Versioned versions");
                }

                AddNormalized(languages, language.Key, ReadOnly(versions), "Versioned languages");
            }

            return ReadOnly(languages);
        }

        private static Dictionary<string, string> CopyMutableFields(IReadOnlyDictionary<string, string> source)
        {
            var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in source)
                fields.Add(field.Key, field.Value);
            return fields;
        }

        private static void AddNormalized<T>(Dictionary<string, T> target, string key, T value, string scope)
        {
            if (key == null)
                throw new InvalidOperationException(scope + " keys cannot be null.");
            if (target.ContainsKey(key))
                throw new InvalidOperationException(scope + " keys must be unique using ordinal case-insensitive comparison. Duplicate key: " + key);
            target.Add(key, value);
        }

        private static IReadOnlyDictionary<TKey, TValue> ReadOnly<TKey, TValue>(Dictionary<TKey, TValue> source)
        {
            return new ReadOnlyDictionary<TKey, TValue>(source);
        }

        private static int? ParseNumericVersion(string version)
        {
            return int.TryParse(version, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0
                ? parsed
                : (int?)null;
        }
    }
}
