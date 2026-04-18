using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Instructions;

namespace Nevnet.Sitecore.Migration.Source
{
    public interface ISourceRepository
    {
        string DatabaseName { get; }
        int ItemCount { get; }

        Task<SourceItem> GetByIdAsync(Guid id, IPathContext context, CancellationToken cancellationToken = default);
        Task<SourceItem> GetByPathAsync(string path, IPathContext context, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<SourceItem>> GetChildrenAsync(Guid parentId, IPathContext context, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<SourceItem>> EnumerateScopeAsync(string rootPath, ScopeKind scope, IPathContext executionContext, CancellationToken cancellationToken = default);
        Task<FieldContainer> GetFieldsAsync(Guid id, IPathContext context, CancellationToken cancellationToken = default);
        Task<string> GetTemplateNameAsync(Guid templateId, CancellationToken cancellationToken = default);
    }
}
