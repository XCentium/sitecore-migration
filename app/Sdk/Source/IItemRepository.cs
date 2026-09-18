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

        /// <summary>
        /// Resolves item metadata by ID from the repository index. Implementations must not load field values here.
        /// </summary>
        ItemData GetById(Guid id);

        /// <summary>
        /// Resolves child item metadata from the repository index. Implementations must not load field values here.
        /// </summary>
        IReadOnlyList<ItemData> GetChildren(Guid parentId);

        /// <summary>
        /// Resolves item metadata by path from the repository index. Implementations must not load field values here.
        /// </summary>
        ItemData GetByPath(string path);

        Task<ItemData> GetByIdAsync(Guid id, IPathContext context, CancellationToken cancellationToken = default);
        Task<ItemData> GetByPathAsync(string path, IPathContext context, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ItemData>> GetChildrenAsync(Guid parentId, IPathContext context, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<ItemData>> EnumerateScopeAsync(string rootPath, ScopeKind scope, IPathContext executionContext, CancellationToken cancellationToken = default);

        /// <summary>
        /// Loads repository-backed field values. Field loading is intentionally async and may parse serialized item files.
        /// </summary>
        Task<ItemFieldSnapshot> GetFieldsAsync(Guid id, IPathContext context, CancellationToken cancellationToken = default);
        Task<string> GetBlobValueAsync(Guid id, IPathContext context, string language = null, string version = null, CancellationToken cancellationToken = default);
        Task<string> GetTemplateNameAsync(Guid templateId, CancellationToken cancellationToken = default);
        bool TryGetFinalState(Guid stateId, out bool isFinal);
    }
}
