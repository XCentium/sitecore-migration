using System;
using System.Collections.Generic;
using Nevnet.Sitecore.Migration.Instructions;

namespace Nevnet.Sitecore.Migration.Source
{
    public interface ISourceRepository
    {
        string DatabaseName { get; }
        int ItemCount { get; }

        SourceItem GetById(Guid id, IPathContext context);
        SourceItem GetByPath(string path, IPathContext context);
        IEnumerable<SourceItem> GetChildren(Guid parentId, IPathContext context);
        IEnumerable<SourceItem> EnumerateScope(string rootPath, ScopeKind scope, IPathContext executionContext);
        FieldContainer GetFields(Guid id, IPathContext context);
        string GetTemplateName(Guid templateId);
    }
}
