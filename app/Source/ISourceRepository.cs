using System;
using System.Collections.Generic;
using Nevnet.Sitecore.Migration.Instructions;

namespace Nevnet.Sitecore.Migration.Source
{
    public interface ISourceRepository
    {
        string DatabaseName { get; }
        int ItemCount { get; }

        IPathExecutionScope BeginPathScope();
        SourceItem GetById(Guid id, IPathExecutionScope scope);
        SourceItem GetByPath(string path, IPathExecutionScope scope);
        IEnumerable<SourceItem> GetChildren(Guid parentId, IPathExecutionScope scope);
        IEnumerable<SourceItem> EnumerateScope(string rootPath, ScopeKind scope, IPathExecutionScope executionScope);
        FieldContainer GetFields(Guid id, IPathExecutionScope scope);
        string GetTemplateName(Guid templateId);
    }
}
