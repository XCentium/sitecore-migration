using System.Collections.Generic;
using Nevnet.Sitecore.Migration.Sdk.Instructions;

namespace Nevnet.Sitecore.Migration.Sdk.Source
{
    public interface IItemFields
    {
        IReadOnlyDictionary<string, string> Shared { get; }
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Unversioned { get; }
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> Versioned { get; }
        IReadOnlyDictionary<string, string> PublishedVersions { get; }

        string this[string fieldName] { get; }

        IReadOnlyDictionary<string, string> ForLanguage(string language);
        IReadOnlyDictionary<string, string> ForVersion(string language, int version);
        IReadOnlyDictionary<string, string> ForVersion(string language, string version);
        bool TryGetShared(string field, out string value);
        bool TryGetUnversioned(string language, string field, out string value);
        bool TryGetVersioned(string language, int version, string field, out string value);
        bool TryGetVersioned(string language, string version, string field, out string value);
        string GetShared(string field, string defaultValue = null);
        string GetUnversioned(string language, string field, string defaultValue = null);
        string GetVersioned(string language, int version, string field, string defaultValue = null);
        string GetVersioned(string language, string version, string field, string defaultValue = null);
        string GetLatestVersion(string language, string field, string defaultValue = null);
        string GetValue(string fieldName, string language = null, int? version = null, string defaultValue = null);
        IFieldContainerSelector Project();
        FieldContainer ToFieldContainer();
    }
}
