using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.Sdk.Instructions
{
    public interface IPathContext
    {
        IItem SourceItem { get; }
        IItem TargetItem { get; }
        IItem RootItem { get; }
        string RootPath { get; }
        Guid? RootId { get; }
        bool IncludeRoot { get; }
        bool IncludeChildren { get; }
        bool IncludeDescendants { get; }
        bool EnableFieldCache { get; }
        IReadOnlyDictionary<Guid, FieldContainer> SourceFieldCache { get; }
        IReadOnlyDictionary<Guid, FieldContainer> TargetFieldCache { get; }
        string Path { get; }

        Task<FieldContainer> GetOrAddSourceFieldsAsync(Guid id, Func<Task<FieldContainer>> loader, CancellationToken cancellationToken = default);
        Task<FieldContainer> GetOrAddTargetFieldsAsync(Guid id, Func<Task<FieldContainer>> loader, CancellationToken cancellationToken = default);
    }
}
