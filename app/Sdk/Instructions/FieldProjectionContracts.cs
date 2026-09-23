using System;
using System.Collections.Generic;

namespace Nevnet.Sitecore.Migration.Sdk.Instructions
{
    public interface IFieldContainerSelector
    {
        IFieldContainerSelector ForLanguage(string language, params int[] versions);
        IFieldContainerSelector ForLanguage(string language, params string[] versions);
        IFieldContainerSelector ForLanguages(params string[] languages);
        IFieldContainerSelector ForVersion(int version);
        IFieldContainerSelector ForVersion(string version);
        IFieldContainerSelector ForFirstVersion();
        IFieldContainerSelector ForFirstVersion(params string[] languages);
        IFieldContainerSelector ForVersions(params int[] versions);
        IFieldContainerSelector ForVersions(params string[] versions);
        IFieldContainerTransform Latest();
        IFieldContainerTransform First();
        IFieldContainerTransform Published();
        IFieldContainerSelector WithShared();
        IFieldContainerSelector WithoutShared();
        FieldContainer Build();
    }

    public interface IFieldContainerTransform
    {
        IFieldContainerTransform NormalizeToFirst();
        IFieldContainerTransform NormalizeToLatest();
        IFieldContainerTransform NormalizeToVersion(int version, bool exactMatchOnly = false, bool keepPaddedVersions = false);
        IFieldContainerTransform NormalizeToPublished();
        IFieldContainerTransform RenameField(string fieldName, string newName);
        IFieldContainerTransform RenameFields(IDictionary<string, string> renameMap);
        IFieldContainerTransform MapField(string fieldName, Func<string, string> transform, string language = null, int? version = null);
        IFieldContainerTransform MapField(string fieldName, Func<string, string> transform, string language = null, string version = null);
        IFieldContainerTransform ResetField(string fieldName, string language = null, int? version = null);
        IFieldContainerTransform ResetField(string fieldName, string language = null, string version = null);
        IFieldContainerTransform SetShared(string field, string value);
        IFieldContainerTransform SetUnversioned(string language, string field, string value);
        IFieldContainerTransform SetVersioned(string language, int version, string field, string value);
        IFieldContainerTransform SetVersioned(string language, string version, string field, string value);
        IFieldContainerTransform SetFirstVersion(string language, string field, string value);
        IFieldContainerTransform SetLatestVersion(string language, string field, string value);
        IFieldContainerTransform SetPublishedVersion(string language, string field, string value);
        IFieldContainerTransform Compute(Action<FieldContainer> action);
        FieldContainer Build();
    }
}
