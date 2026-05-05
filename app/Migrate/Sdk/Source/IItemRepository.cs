using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk.Instructions;

namespace Nevnet.Sitecore.Migration.Sdk.Source
{
    public interface IItemRepository
    {
        string DatabaseName { get; }
        int ItemCount { get; }

        Task<ItemData> GetByIdAsync(Guid id, IPathContext context, CancellationToken cancellationToken = default);
        Task<ItemData> GetByPathAsync(string path, IPathContext context, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ItemData>> GetChildrenAsync(Guid parentId, IPathContext context, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ItemData>> EnumerateScopeAsync(string rootPath, ScopeKind scope, IPathContext executionContext, CancellationToken cancellationToken = default);
        Task<FieldContainer> GetFieldsAsync(Guid id, IPathContext context, CancellationToken cancellationToken = default);
        Task<string> GetBlobValueAsync(Guid id, IPathContext context, string language = null, string version = null, CancellationToken cancellationToken = default);
        Task<string> GetTemplateNameAsync(Guid templateId, CancellationToken cancellationToken = default);
        bool TryGetFinalState(Guid stateId, out bool isFinal);
    }
}
