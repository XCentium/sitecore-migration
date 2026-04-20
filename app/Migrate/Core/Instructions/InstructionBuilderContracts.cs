using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Source;

namespace Nevnet.Sitecore.Migration.Instructions
{
    public interface IMigrationBuilder
    {
        IRootStage Path(string path);
        IRootStage Path(ISourceItem root);
    }

    public interface IRootStage
    {
        IRootStage WithDownloadHost(string downloadHost);
        IAfterScope RootOnly();
        IAfterScope ChildrenOnly();
        IAfterScope DescendantsOnly();
        IAfterScope RootAndChildren();
        IAfterScope RootAndDescendants();
    }

    public interface IAfterScope
    {
        IAfterScope DisableFieldCache();
        IAfterScope WithDownloadHost(string downloadHost);
        IWhenStage When(Func<ISourceItem, bool> predicate);
        IWhenStage When(Func<ISourceItem, IPathContext, bool> predicate);
        IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null);
        IThenStage UpdateFields(Func<ISourceItem, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<ISourceItem, IPathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<IPathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<ISourceItem, Task<FieldContainer>> fields, string itemId = null);
        IThenStage UpdateFields(Func<ISourceItem, IPathContext, Task<FieldContainer>> fields, string itemId = null);
        IThenStage UpdateFields(Func<IPathContext, Task<FieldContainer>> fields, string itemId = null);
        IThenStage RenameItem(string newName, string itemId = null);
        IThenStage MoveItem(string parentId, string itemId = null);
        IThenStage ChangeTemplate(string templateId, string itemId = null);
        IThenStage ResetVersions(string itemId = null);
        IThenStage Then(Func<ISourceItem, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<ISourceItem, IPathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<IPathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<ISourceItem, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<ISourceItem, IPathContext, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<IPathContext, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<ISourceItem, IInstruction> action);
        IThenStage Then(Func<ISourceItem, IPathContext, IInstruction> action);
        IThenStage Then(Func<IPathContext, IInstruction> action);
        IThenStage Then(Func<ISourceItem, Task<IInstruction>> action);
        IThenStage Then(Func<ISourceItem, IPathContext, Task<IInstruction>> action);
        IThenStage Then(Func<IPathContext, Task<IInstruction>> action);
    }

    public interface IWhenStage
    {
        IWhenStage DisableFieldCache();
        IWhenStage WithDownloadHost(string downloadHost);
        IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null);
        IThenStage UpdateFields(Func<ISourceItem, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<ISourceItem, IPathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<IPathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<ISourceItem, Task<FieldContainer>> fields, string itemId = null);
        IThenStage UpdateFields(Func<ISourceItem, IPathContext, Task<FieldContainer>> fields, string itemId = null);
        IThenStage UpdateFields(Func<IPathContext, Task<FieldContainer>> fields, string itemId = null);
        IThenStage RenameItem(string newName, string itemId = null);
        IThenStage MoveItem(string parentId, string itemId = null);
        IThenStage ChangeTemplate(string templateId, string itemId = null);
        IThenStage ResetVersions(string itemId = null);
        IThenStage Then(Func<ISourceItem, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<ISourceItem, IPathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<IPathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<ISourceItem, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<ISourceItem, IPathContext, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<IPathContext, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<ISourceItem, IInstruction> action);
        IThenStage Then(Func<ISourceItem, IPathContext, IInstruction> action);
        IThenStage Then(Func<IPathContext, IInstruction> action);
        IThenStage Then(Func<ISourceItem, Task<IInstruction>> action);
        IThenStage Then(Func<ISourceItem, IPathContext, Task<IInstruction>> action);
        IThenStage Then(Func<IPathContext, Task<IInstruction>> action);
    }

    public interface IThenStage
    {
        IThenStage DisableFieldCache();
        IThenStage WithDownloadHost(string downloadHost);
        IThenStage CreateItem(string itemId = null, string name = null, string parentId = null, string templateId = null);
        IThenStage UpdateFields(Func<ISourceItem, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<ISourceItem, IPathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<IPathContext, FieldContainer> fields, string itemId = null);
        IThenStage UpdateFields(Func<ISourceItem, Task<FieldContainer>> fields, string itemId = null);
        IThenStage UpdateFields(Func<ISourceItem, IPathContext, Task<FieldContainer>> fields, string itemId = null);
        IThenStage UpdateFields(Func<IPathContext, Task<FieldContainer>> fields, string itemId = null);
        IThenStage RenameItem(string newName, string itemId = null);
        IThenStage MoveItem(string parentId, string itemId = null);
        IThenStage ChangeTemplate(string templateId, string itemId = null);
        IThenStage ResetVersions(string itemId = null);
        IThenStage Then(Func<ISourceItem, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<ISourceItem, IPathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<IPathContext, IEnumerable<IInstruction>> action);
        IThenStage Then(Func<ISourceItem, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<ISourceItem, IPathContext, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<IPathContext, Task<IEnumerable<IInstruction>>> action);
        IThenStage Then(Func<ISourceItem, IInstruction> action);
        IThenStage Then(Func<ISourceItem, IPathContext, IInstruction> action);
        IThenStage Then(Func<IPathContext, IInstruction> action);
        IThenStage Then(Func<ISourceItem, Task<IInstruction>> action);
        IThenStage Then(Func<ISourceItem, IPathContext, Task<IInstruction>> action);
        IThenStage Then(Func<IPathContext, Task<IInstruction>> action);
        IWhenStage When(Func<ISourceItem, bool> predicate);
        IWhenStage When(Func<ISourceItem, IPathContext, bool> predicate);
        IRootStage Path(string path);
        IRootStage Path(ISourceItem root);
    }
}
