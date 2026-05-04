using System;
using System.Collections.Generic;
using Nevnet.Sitecore.Migration.Instructions;

namespace Nevnet.Sitecore.Migration.Source
{
    public interface ISourceItem
    {
        ISourceRepository Repository { get; }
        IPathContext Context { get; }
        Guid Id { get; }
        Guid ParentId { get; }
        ISourceItem Parent { get; }
        IReadOnlyList<ISourceItem> Children { get; }
        Guid TemplateId { get; }
        string Name { get; }
        string Path { get; }
        string FilePath { get; }
        string Database { get; }
        FieldContainer Fields { get; }
    }
}
