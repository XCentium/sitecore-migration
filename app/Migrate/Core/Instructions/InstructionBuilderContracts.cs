using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Source;

namespace Nevnet.Sitecore.Migration.Instructions
{
    public interface IMigrationBuilder
    {
        IRootStage Path(string path);
        IRootStage Path(params string[] paths);
        IRootStage Path(ISourceItem root);
    }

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
        IFieldContainerTransform Published(IPathContext context);
        IFieldContainerSelector WithShared();
        IFieldContainerSelector WithoutShared();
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
        IFieldContainerTransform SetUnversioned(string lang, string field, string value);
        IFieldContainerTransform SetVersioned(string lang, int version, string field, string value);
        IFieldContainerTransform SetVersioned(string lang, string version, string field, string value);
        IFieldContainerTransform SetFirstVersion(string lang, string field, string value);
        IFieldContainerTransform Compute(Action<FieldContainer> action);
        FieldContainer Build();
    }

    public interface IRootStage
    {
        IRootStage Path(string path);
        IRootStage Path(params string[] paths);
        IRootStage Path(ISourceItem root);
        IAfterScope RootOnly();
        IAfterScope ChildrenOnly();
        IAfterScope DescendantsOnly();
        IAfterScope RootAndChildren();
        IAfterScope RootAndDescendants();
    }

    public interface IAfterScope
    {
        IAfterScope DisableFieldCache();
        IWhenStage When(Func<IPathContext, bool> predicate);
        IWhenStage When(Func<IPathContext, FieldContainer, bool> predicate);
        IThenStage CreateItem(Func<IPathContext, CreateItemInstruction> create);
        IThenStage CreateItem(Func<IPathContext, IEnumerable<CreateItemInstruction>> create);
        IThenStage CreateItem(Func<IPathContext, string> itemId = null, Func<IPathContext, string> name = null, Func<IPathContext, string> parentId = null, Func<IPathContext, Guid> templateId = null);
        IThenStage UpdateFields(Func<IPathContext, UpdateFieldsInstruction> update);
        IThenStage UpdateFields(Func<IPathContext, IEnumerable<UpdateFieldsInstruction>> update);
        IThenStage UpdateFields(Func<IPathContext, FieldContainer> fields, Func<IPathContext, string> itemId = null);
        IThenStage RenameItem(string newName, string itemId = null);
        IThenStage RenameItem(Func<IPathContext, RenameItemInstruction> rename);
        IThenStage RenameItem(Func<IPathContext, IEnumerable<RenameItemInstruction>> rename);
        IThenStage RenameItem(Func<IPathContext, string> name, Func<IPathContext, string> itemId = null);
        IThenStage MoveItem(string parentId, string itemId = null);
        IThenStage MoveItem(Func<IPathContext, MoveItemInstruction> move);
        IThenStage MoveItem(Func<IPathContext, IEnumerable<MoveItemInstruction>> move);
        IThenStage MoveItem(Func<IPathContext, string> parentId, Func<IPathContext, string> itemId = null);
        IThenStage ChangeTemplate(string templateId, string itemId = null);
        IThenStage ChangeTemplate(Guid templateId, string itemId = null);
        IThenStage ChangeTemplate(Func<IPathContext, ChangeTemplateInstruction> change);
        IThenStage ChangeTemplate(Func<IPathContext, IEnumerable<ChangeTemplateInstruction>> change);
        IThenStage ChangeTemplate(Func<IPathContext, Guid> templateId, Func<IPathContext, string> itemId = null);
        IThenStage ResetVersions(Func<IPathContext, ResetVersionsInstruction> reset);
        IThenStage ResetVersions(Func<IPathContext, IEnumerable<ResetVersionsInstruction>> reset);
        IThenStage ResetVersions(Func<IPathContext, string> itemId = null);
        IThenStage Then(Func<IPathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<IPathContext, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<IPathContext, IAsyncEnumerable<IInstruction>> action);
        IThenStage Then(Func<IPathContext, IInstruction> action);
        IThenStage Then(Func<IPathContext, Task<IInstruction>> action);
        IThenStage AsParallel(int maxDegreeOfParallelism = 0);
        IRootStage Path(string path);
        IRootStage Path(params string[] paths);
        IRootStage Path(ISourceItem root);
    }

    public interface IWhenStage
    {
        IWhenStage DisableFieldCache();
        IThenStage CreateItem(Func<IPathContext, CreateItemInstruction> create);
        IThenStage CreateItem(Func<IPathContext, IEnumerable<CreateItemInstruction>> create);
        IThenStage CreateItem(Func<IPathContext, string> itemId = null, Func<IPathContext, string> name = null, Func<IPathContext, string> parentId = null, Func<IPathContext, Guid> templateId = null);
        IThenStage UpdateFields(Func<IPathContext, UpdateFieldsInstruction> update);
        IThenStage UpdateFields(Func<IPathContext, IEnumerable<UpdateFieldsInstruction>> update);
        IThenStage UpdateFields(Func<IPathContext, FieldContainer> fields, Func<IPathContext, string> itemId = null);
        IThenStage RenameItem(string newName, string itemId = null);
        IThenStage RenameItem(Func<IPathContext, RenameItemInstruction> rename);
        IThenStage RenameItem(Func<IPathContext, IEnumerable<RenameItemInstruction>> rename);
        IThenStage RenameItem(Func<IPathContext, string> name, Func<IPathContext, string> itemId = null);
        IThenStage MoveItem(string parentId, string itemId = null);
        IThenStage MoveItem(Func<IPathContext, MoveItemInstruction> move);
        IThenStage MoveItem(Func<IPathContext, IEnumerable<MoveItemInstruction>> move);
        IThenStage MoveItem(Func<IPathContext, string> parentId, Func<IPathContext, string> itemId = null);
        IThenStage ChangeTemplate(string templateId, string itemId = null);
        IThenStage ChangeTemplate(Guid templateId, string itemId = null);
        IThenStage ChangeTemplate(Func<IPathContext, ChangeTemplateInstruction> change);
        IThenStage ChangeTemplate(Func<IPathContext, IEnumerable<ChangeTemplateInstruction>> change);
        IThenStage ChangeTemplate(Func<IPathContext, Guid> templateId, Func<IPathContext, string> itemId = null);
        IThenStage ResetVersions(Func<IPathContext, ResetVersionsInstruction> reset);
        IThenStage ResetVersions(Func<IPathContext, IEnumerable<ResetVersionsInstruction>> reset);
        IThenStage ResetVersions(Func<IPathContext, string> itemId = null);
        IThenStage Then(Func<IPathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<IPathContext, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<IPathContext, IAsyncEnumerable<IInstruction>> action);
        IThenStage Then(Func<IPathContext, IInstruction> action);
        IThenStage Then(Func<IPathContext, Task<IInstruction>> action);
        IThenStage AsParallel(int maxDegreeOfParallelism = 0);
    }

    public interface IThenStage
    {
        IThenStage DisableFieldCache();
        IThenStage CreateItem(Func<IPathContext, CreateItemInstruction> create);
        IThenStage CreateItem(Func<IPathContext, IEnumerable<CreateItemInstruction>> create);
        IThenStage CreateItem(Func<IPathContext, string> itemId = null, Func<IPathContext, string> name = null, Func<IPathContext, string> parentId = null, Func<IPathContext, Guid> templateId = null);
        IThenStage UpdateFields(Func<IPathContext, UpdateFieldsInstruction> update);
        IThenStage UpdateFields(Func<IPathContext, IEnumerable<UpdateFieldsInstruction>> update);
        IThenStage UpdateFields(Func<IPathContext, FieldContainer> fields, Func<IPathContext, string> itemId = null);
        IThenStage RenameItem(string newName, string itemId = null);
        IThenStage RenameItem(Func<IPathContext, RenameItemInstruction> rename);
        IThenStage RenameItem(Func<IPathContext, IEnumerable<RenameItemInstruction>> rename);
        IThenStage RenameItem(Func<IPathContext, string> name, Func<IPathContext, string> itemId = null);
        IThenStage MoveItem(string parentId, string itemId = null);
        IThenStage MoveItem(Func<IPathContext, MoveItemInstruction> move);
        IThenStage MoveItem(Func<IPathContext, IEnumerable<MoveItemInstruction>> move);
        IThenStage MoveItem(Func<IPathContext, string> parentId, Func<IPathContext, string> itemId = null);
        IThenStage ChangeTemplate(string templateId, string itemId = null);
        IThenStage ChangeTemplate(Guid templateId, string itemId = null);
        IThenStage ChangeTemplate(Func<IPathContext, ChangeTemplateInstruction> change);
        IThenStage ChangeTemplate(Func<IPathContext, IEnumerable<ChangeTemplateInstruction>> change);
        IThenStage ChangeTemplate(Func<IPathContext, Guid> templateId, Func<IPathContext, string> itemId = null);
        IThenStage ResetVersions(Func<IPathContext, ResetVersionsInstruction> reset);
        IThenStage ResetVersions(Func<IPathContext, IEnumerable<ResetVersionsInstruction>> reset);
        IThenStage ResetVersions(Func<IPathContext, string> itemId = null);
        IThenStage Then(Func<IPathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<IPathContext, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<IPathContext, IAsyncEnumerable<IInstruction>> action);
        IThenStage Then(Func<IPathContext, IInstruction> action);
        IThenStage Then(Func<IPathContext, Task<IInstruction>> action);
        IThenStage AsParallel(int maxDegreeOfParallelism = 0);
        IWhenStage When(Func<IPathContext, bool> predicate);
        IWhenStage When(Func<IPathContext, FieldContainer, bool> predicate);
        IRootStage Path(string path);
        IRootStage Path(params string[] paths);
        IRootStage Path(ISourceItem root);
    }
}
