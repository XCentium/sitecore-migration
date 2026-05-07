using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using Nevnet.Sitecore.Migration.Sdk.Instructions;

namespace Nevnet.Sitecore.Migration.Sdk.Source
{
    public sealed class ItemFieldSnapshot : IItemFields
    {
        private static readonly IReadOnlyDictionary<string, string> EmptyFields =
            new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));

        private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> EmptyUnversioned =
            new ReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>(new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase));

        private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> EmptyVersioned =
            new ReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>>(new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>>(StringComparer.OrdinalIgnoreCase));

        private readonly FieldContainer container;

        private ItemFieldSnapshot(FieldContainer container)
        {
            this.container = container?.Clone() ?? new FieldContainer();
            Shared = WrapShared(this.container.Shared);
            Unversioned = WrapUnversioned(this.container.Unversioned);
            Versioned = WrapVersioned(this.container.Versioned);
        }

        public IReadOnlyDictionary<string, string> Shared { get; }
        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Unversioned { get; }
        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> Versioned { get; }
        public string this[string fieldName] => GetValue(fieldName);

        public static ItemFieldSnapshot Empty { get; } = new ItemFieldSnapshot(new FieldContainer());

        public static ItemFieldSnapshot FromContainer(FieldContainer container)
        {
            return new ItemFieldSnapshot(container);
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

        public string GetValue(string fieldName, string language = null, int? version = null, string defaultValue = null)
        {
            if (string.IsNullOrWhiteSpace(fieldName))
                return defaultValue;

            if (TryGetShared(fieldName, out var sharedValue))
                return sharedValue;

            if (!string.IsNullOrWhiteSpace(language) && version.HasValue && TryGetVersioned(language, version.Value, fieldName, out var versionedValue))
                return versionedValue;

            if (!string.IsNullOrWhiteSpace(language) && TryGetUnversioned(language, fieldName, out var unversionedValue))
                return unversionedValue;

            foreach (var lang in Unversioned.Values)
                if (lang.TryGetValue(fieldName, out var unversioned))
                    return unversioned;

            foreach (var lang in Versioned.Values)
            {
                var latestVersion = lang.Keys
                    .OrderByDescending(ParseVersionKey)
                    .FirstOrDefault();
                if (latestVersion != null && lang.TryGetValue(latestVersion, out var map) && map.TryGetValue(fieldName, out var versioned))
                    return versioned;
            }

            return defaultValue;
        }

        public IFieldContainerSelector Project()
        {
            return ToFieldContainer().Project();
        }

        public FieldContainer ToFieldContainer()
        {
            return container.Clone();
        }

        private static IReadOnlyDictionary<string, string> WrapShared(Dictionary<string, string> source)
        {
            return source == null
                ? EmptyFields
                : new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(source, StringComparer.OrdinalIgnoreCase));
        }

        private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> WrapUnversioned(Dictionary<string, Dictionary<string, string>> source)
        {
            if (source == null)
                return EmptyUnversioned;

            return new ReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>(
                source.ToDictionary(
                    pair => pair.Key,
                    pair => (IReadOnlyDictionary<string, string>)new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(pair.Value ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase)),
                    StringComparer.OrdinalIgnoreCase));
        }

        private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> WrapVersioned(Dictionary<string, Dictionary<string, Dictionary<string, string>>> source)
        {
            if (source == null)
                return EmptyVersioned;

            return new ReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>>(
                source.ToDictionary(
                    language => language.Key,
                    language => (IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>)new ReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>(
                        (language.Value ?? new Dictionary<string, Dictionary<string, string>>())
                            .ToDictionary(
                                version => version.Key,
                                version => (IReadOnlyDictionary<string, string>)new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(version.Value ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase)),
                                StringComparer.OrdinalIgnoreCase)),
                    StringComparer.OrdinalIgnoreCase));
        }

        private static int ParseVersionKey(string version)
        {
            if (string.Equals(version, FieldContainer.FirstVersionKey, StringComparison.OrdinalIgnoreCase))
                return 1;

            if (string.Equals(version, FieldContainer.PublishedVersionKey, StringComparison.OrdinalIgnoreCase))
                return int.MaxValue - 1;

            if (string.Equals(version, FieldContainer.LatestVersionKey, StringComparison.OrdinalIgnoreCase))
                return int.MaxValue;

            return int.TryParse(version, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : int.MinValue;
        }
    }
}
