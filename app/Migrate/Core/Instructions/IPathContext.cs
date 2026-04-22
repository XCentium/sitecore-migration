using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Source;

namespace Nevnet.Sitecore.Migration.Instructions
{
    public interface IPathContext
    {
        Nevnet.Sitecore.Migration.Source.ISourceItem Item { get; }
        Nevnet.Sitecore.Migration.Source.ISourceItem RootItem { get; }
        string RootPath { get; }
        Guid? RootId { get; }
        bool IncludeRoot { get; }
        bool IncludeChildren { get; }
        bool IncludeDescendants { get; }
        bool EnableFieldCache { get; }
        string DownloadHost { get; }
        IReadOnlyDictionary<Guid, FieldContainer> FieldCache { get; }
        string Path { get; }

        void QueueBlobDownloadRequest(BlobDownloadRequest request);
        IReadOnlyList<BlobDownloadRequest> DequeueBlobDownloadRequests();
        Task<FieldContainer> GetOrAddFieldsAsync(Guid id, Func<Task<FieldContainer>> loader, CancellationToken cancellationToken = default);
    }
}
