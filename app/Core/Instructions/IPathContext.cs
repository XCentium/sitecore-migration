using System;
using System.Collections.Generic;
using Nevnet.Sitecore.Migration.Source;

namespace Nevnet.Sitecore.Migration.Instructions
{
    public interface IPathContext
    {
        SourceItem Item { get; }
        SourceItem RootItem { get; }
        string RootPath { get; }
        Guid? RootId { get; }
        bool IncludeRoot { get; }
        bool IncludeChildren { get; }
        bool IncludeDescendants { get; }
        bool EnableFieldCache { get; }
        IReadOnlyDictionary<Guid, FieldContainer> FieldCache { get; }
        string Path { get; }

        FieldContainer GetOrAddFields(Guid id, Func<FieldContainer> loader);
    }
}
