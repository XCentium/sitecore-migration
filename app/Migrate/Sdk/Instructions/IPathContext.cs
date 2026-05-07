using System;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Sdk.Instructions
{
    public interface IPathContext
    {
        IItem SourceItem { get; }

        /// <summary>
        /// Gets the target item with the same ID as the current source item, or null when no target repository or item exists.
        /// This is metadata-only and must be resolved from an index-backed lookup, not by loading fields.
        /// </summary>
        IItem TargetItem { get; }

        IItem RootItem { get; }
        string RootPath { get; }
        Guid? RootId { get; }
        bool IncludeRoot { get; }
        bool IncludeChildren { get; }
        bool IncludeDescendants { get; }
        bool EnableFieldCache { get; }
        string Path { get; }
    }
}
