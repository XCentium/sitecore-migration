using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Sdk.Instructions
{
    public interface IMigrationBuilder
    {
        IRootStage Path(string path);
        IRootStage Path(params string[] paths);
        IRootStage Path(IItem root);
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
        IRootStage Path(IItem root);
        IAfterScope RootOnly();
        IAfterScope ChildrenOnly();
        IAfterScope DescendantsOnly();
        IAfterScope RootAndChildren();
        IAfterScope RootAndDescendants();
    }

    public interface IAfterScope : IActionStage<IAfterScope>
    {
        IRootStage Path(string path);
        IRootStage Path(params string[] paths);
        IRootStage Path(IItem root);
    }

    public interface IWhenStage : IActionStage<IWhenStage>
    {
    }

    public interface IThenStage : IActionStage<IThenStage>
    {
        IRootStage Path(string path);
        IRootStage Path(params string[] paths);
        IRootStage Path(IItem root);
    }

    public interface IActionStage<out TStage>
    {
        TStage DisableFieldCache();
        IWhenStage When(Func<IPathContext, bool> predicate);
        IWhenStage When(Func<IPathContext, IItemFields, bool> predicate);
        IWhenStage When(Func<IPathContext, IItemFields, IItemFields, bool> predicate);
        IWhenStage WhenAsync(Func<IPathContext, Task<bool>> predicate);
        IWhenStage WhenAsync(Func<IPathContext, IItemFields, Task<bool>> predicate);
        IWhenStage WhenAsync(Func<IPathContext, IItemFields, IItemFields, Task<bool>> predicate);

        IThenStage CreateItem(Func<IPathContext, CreateItemInstruction> create);
        IThenStage CreateItem(Func<IPathContext, IEnumerable<CreateItemInstruction>> create);
        IThenStage CreateItem(Func<IPathContext, IItemFields, CreateItemInstruction> create);
        IThenStage CreateItem(Func<IPathContext, IItemFields, IEnumerable<CreateItemInstruction>> create);
        IThenStage CreateItem(Func<IPathContext, IItemFields, IItemFields, CreateItemInstruction> create);
        IThenStage CreateItem(Func<IPathContext, IItemFields, IItemFields, IEnumerable<CreateItemInstruction>> create);
        IThenStage CreateItem(Func<IPathContext, string> itemId = null, Func<IPathContext, string> name = null, Func<IPathContext, string> parentId = null, Func<IPathContext, Guid> templateId = null);
        IThenStage CreateItemAsync(Func<IPathContext, Task<CreateItemInstruction>> create);
        IThenStage CreateItemAsync(Func<IPathContext, Task<IEnumerable<CreateItemInstruction>>> create);
        IThenStage CreateItemAsync(Func<IPathContext, IItemFields, Task<CreateItemInstruction>> create);
        IThenStage CreateItemAsync(Func<IPathContext, IItemFields, Task<IEnumerable<CreateItemInstruction>>> create);
        IThenStage CreateItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<CreateItemInstruction>> create);
        IThenStage CreateItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<IEnumerable<CreateItemInstruction>>> create);

        IThenStage UpdateFields(Func<IPathContext, FieldContainer> fields, Func<IPathContext, string> itemId = null);
        IThenStage UpdateFields(Func<IPathContext, IItemFields, FieldContainer> fields, Func<IPathContext, string> itemId = null);
        IThenStage UpdateFields(Func<IPathContext, IItemFields, IItemFields, FieldContainer> fields, Func<IPathContext, string> itemId = null);
        IThenStage UpdateFields(Func<IPathContext, UpdateFieldsInstruction> update);
        IThenStage UpdateFields(Func<IPathContext, IEnumerable<UpdateFieldsInstruction>> update);
        IThenStage UpdateFieldsAsync(Func<IPathContext, Task<FieldContainer>> fields, Func<IPathContext, string> itemId = null);
        IThenStage UpdateFieldsAsync(Func<IPathContext, IItemFields, Task<FieldContainer>> fields, Func<IPathContext, string> itemId = null);
        IThenStage UpdateFieldsAsync(Func<IPathContext, IItemFields, IItemFields, Task<FieldContainer>> fields, Func<IPathContext, string> itemId = null);
        IThenStage UpdateFieldsAsync(Func<IPathContext, Task<UpdateFieldsInstruction>> update);
        IThenStage UpdateFieldsAsync(Func<IPathContext, Task<IEnumerable<UpdateFieldsInstruction>>> update);

        IThenStage RenameItem(string newName, string itemId = null);
        IThenStage RenameItem(Func<IPathContext, RenameItemInstruction> rename);
        IThenStage RenameItem(Func<IPathContext, IEnumerable<RenameItemInstruction>> rename);
        IThenStage RenameItem(Func<IPathContext, IItemFields, RenameItemInstruction> rename);
        IThenStage RenameItem(Func<IPathContext, IItemFields, IEnumerable<RenameItemInstruction>> rename);
        IThenStage RenameItem(Func<IPathContext, IItemFields, IItemFields, RenameItemInstruction> rename);
        IThenStage RenameItem(Func<IPathContext, IItemFields, IItemFields, IEnumerable<RenameItemInstruction>> rename);
        IThenStage RenameItem(Func<IPathContext, string> name, Func<IPathContext, string> itemId = null);
        IThenStage RenameItemAsync(Func<IPathContext, Task<RenameItemInstruction>> rename);
        IThenStage RenameItemAsync(Func<IPathContext, Task<IEnumerable<RenameItemInstruction>>> rename);
        IThenStage RenameItemAsync(Func<IPathContext, IItemFields, Task<RenameItemInstruction>> rename);
        IThenStage RenameItemAsync(Func<IPathContext, IItemFields, Task<IEnumerable<RenameItemInstruction>>> rename);
        IThenStage RenameItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<RenameItemInstruction>> rename);
        IThenStage RenameItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<IEnumerable<RenameItemInstruction>>> rename);

        IThenStage MoveItem(string parentId, string itemId = null);
        IThenStage MoveItem(Func<IPathContext, MoveItemInstruction> move);
        IThenStage MoveItem(Func<IPathContext, IEnumerable<MoveItemInstruction>> move);
        IThenStage MoveItem(Func<IPathContext, IItemFields, MoveItemInstruction> move);
        IThenStage MoveItem(Func<IPathContext, IItemFields, IEnumerable<MoveItemInstruction>> move);
        IThenStage MoveItem(Func<IPathContext, IItemFields, IItemFields, MoveItemInstruction> move);
        IThenStage MoveItem(Func<IPathContext, IItemFields, IItemFields, IEnumerable<MoveItemInstruction>> move);
        IThenStage MoveItem(Func<IPathContext, string> parentId, Func<IPathContext, string> itemId = null);
        IThenStage MoveItemAsync(Func<IPathContext, Task<MoveItemInstruction>> move);
        IThenStage MoveItemAsync(Func<IPathContext, Task<IEnumerable<MoveItemInstruction>>> move);
        IThenStage MoveItemAsync(Func<IPathContext, IItemFields, Task<MoveItemInstruction>> move);
        IThenStage MoveItemAsync(Func<IPathContext, IItemFields, Task<IEnumerable<MoveItemInstruction>>> move);
        IThenStage MoveItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<MoveItemInstruction>> move);
        IThenStage MoveItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<IEnumerable<MoveItemInstruction>>> move);

        IThenStage DeleteItem();
        IThenStage DeleteItem(Func<IPathContext, DeleteItemInstruction> delete);
        IThenStage DeleteItem(Func<IPathContext, IEnumerable<DeleteItemInstruction>> delete);
        IThenStage DeleteItem(Func<IPathContext, IItemFields, DeleteItemInstruction> delete);
        IThenStage DeleteItem(Func<IPathContext, IItemFields, IEnumerable<DeleteItemInstruction>> delete);
        IThenStage DeleteItem(Func<IPathContext, IItemFields, IItemFields, DeleteItemInstruction> delete);
        IThenStage DeleteItem(Func<IPathContext, IItemFields, IItemFields, IEnumerable<DeleteItemInstruction>> delete);
        IThenStage DeleteItemAsync(Func<IPathContext, Task<DeleteItemInstruction>> delete);
        IThenStage DeleteItemAsync(Func<IPathContext, Task<IEnumerable<DeleteItemInstruction>>> delete);
        IThenStage DeleteItemAsync(Func<IPathContext, IItemFields, Task<DeleteItemInstruction>> delete);
        IThenStage DeleteItemAsync(Func<IPathContext, IItemFields, Task<IEnumerable<DeleteItemInstruction>>> delete);
        IThenStage DeleteItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<DeleteItemInstruction>> delete);
        IThenStage DeleteItemAsync(Func<IPathContext, IItemFields, IItemFields, Task<IEnumerable<DeleteItemInstruction>>> delete);

        IThenStage ChangeTemplate(string templateId, string itemId = null);
        IThenStage ChangeTemplate(Guid templateId, string itemId = null);
        IThenStage ChangeTemplate(Func<IPathContext, ChangeTemplateInstruction> change);
        IThenStage ChangeTemplate(Func<IPathContext, IEnumerable<ChangeTemplateInstruction>> change);
        IThenStage ChangeTemplate(Func<IPathContext, IItemFields, ChangeTemplateInstruction> change);
        IThenStage ChangeTemplate(Func<IPathContext, IItemFields, IEnumerable<ChangeTemplateInstruction>> change);
        IThenStage ChangeTemplate(Func<IPathContext, IItemFields, IItemFields, ChangeTemplateInstruction> change);
        IThenStage ChangeTemplate(Func<IPathContext, IItemFields, IItemFields, IEnumerable<ChangeTemplateInstruction>> change);
        IThenStage ChangeTemplate(Func<IPathContext, Guid> templateId, Func<IPathContext, string> itemId = null);
        IThenStage ChangeTemplateAsync(Func<IPathContext, Task<ChangeTemplateInstruction>> change);
        IThenStage ChangeTemplateAsync(Func<IPathContext, Task<IEnumerable<ChangeTemplateInstruction>>> change);
        IThenStage ChangeTemplateAsync(Func<IPathContext, IItemFields, Task<ChangeTemplateInstruction>> change);
        IThenStage ChangeTemplateAsync(Func<IPathContext, IItemFields, Task<IEnumerable<ChangeTemplateInstruction>>> change);
        IThenStage ChangeTemplateAsync(Func<IPathContext, IItemFields, IItemFields, Task<ChangeTemplateInstruction>> change);
        IThenStage ChangeTemplateAsync(Func<IPathContext, IItemFields, IItemFields, Task<IEnumerable<ChangeTemplateInstruction>>> change);

        IThenStage ResetVersions(Func<IPathContext, ResetVersionsInstruction> reset);
        IThenStage ResetVersions(Func<IPathContext, IEnumerable<ResetVersionsInstruction>> reset);
        IThenStage ResetVersions(Func<IPathContext, IItemFields, ResetVersionsInstruction> reset);
        IThenStage ResetVersions(Func<IPathContext, IItemFields, IEnumerable<ResetVersionsInstruction>> reset);
        IThenStage ResetVersions(Func<IPathContext, IItemFields, IItemFields, ResetVersionsInstruction> reset);
        IThenStage ResetVersions(Func<IPathContext, IItemFields, IItemFields, IEnumerable<ResetVersionsInstruction>> reset);
        IThenStage ResetVersions(Func<IPathContext, string> itemId = null);
        IThenStage ResetVersionsAsync(Func<IPathContext, Task<ResetVersionsInstruction>> reset);
        IThenStage ResetVersionsAsync(Func<IPathContext, Task<IEnumerable<ResetVersionsInstruction>>> reset);
        IThenStage ResetVersionsAsync(Func<IPathContext, IItemFields, Task<ResetVersionsInstruction>> reset);
        IThenStage ResetVersionsAsync(Func<IPathContext, IItemFields, Task<IEnumerable<ResetVersionsInstruction>>> reset);
        IThenStage ResetVersionsAsync(Func<IPathContext, IItemFields, IItemFields, Task<ResetVersionsInstruction>> reset);
        IThenStage ResetVersionsAsync(Func<IPathContext, IItemFields, IItemFields, Task<IEnumerable<ResetVersionsInstruction>>> reset);

        IThenStage Then(Func<IPathContext, IInstruction> action);
        IThenStage Then(Func<IPathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<IPathContext, IItemFields, IInstruction> action);
        IThenStage Then(Func<IPathContext, IItemFields, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<IPathContext, IItemFields, IItemFields, IInstruction> action);
        IThenStage Then(Func<IPathContext, IItemFields, IItemFields, IEnumerable<IInstruction>> action);
        IThenStage ThenAsync(Func<IPathContext, Task<IInstruction>> action);
        IThenStage ThenAsync(Func<IPathContext, Task<IEnumerable<IInstruction>>> action);
        IThenStage ThenAsync(Func<IPathContext, IItemFields, Task<IInstruction>> action);
        IThenStage ThenAsync(Func<IPathContext, IItemFields, Task<IEnumerable<IInstruction>>> action);
        IThenStage ThenAsync(Func<IPathContext, IItemFields, IItemFields, Task<IInstruction>> action);
        IThenStage ThenAsync(Func<IPathContext, IItemFields, IItemFields, Task<IEnumerable<IInstruction>>> action);

        IThenStage AsParallel(int maxDegreeOfParallelism = 0);
    }
}
