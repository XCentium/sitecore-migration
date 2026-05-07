using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Instructions;

namespace Nevnet.Sitecore.Migration.Sdk.Source
{
    public interface IItem
    {
        IItemRepository Repository { get; }
        IPathContext Context { get; }
        Guid Id { get; }
        Guid ParentId { get; }
        IItem Parent { get; }
        IReadOnlyList<IItem> Children { get; }
        Guid TemplateId { get; }
        string Name { get; }
        string Path { get; }
        string FilePath { get; }
        string Database { get; }
        Task<IItemFields> GetFieldsAsync(CancellationToken cancellationToken = default);
    }
}
