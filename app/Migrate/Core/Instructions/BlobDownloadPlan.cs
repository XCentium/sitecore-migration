using System;
using System.Collections.Generic;
using System.Linq;

namespace Nevnet.Sitecore.Migration.Instructions
{
    internal sealed class BlobDownloadPlan
    {
        private readonly List<BlobDownloadRequest> requests = new List<BlobDownloadRequest>();

        public void Queue(BlobDownloadRequest request)
        {
            if (request == null)
                return;

            requests.Add(request.Clone());
        }

        public IReadOnlyList<BlobDownloadRequest> DequeueAll()
        {
            if (requests.Count == 0)
                return Array.Empty<BlobDownloadRequest>();

            var clone = requests
                .Where(request => request != null)
                .Select(request => request.Clone())
                .ToArray();

            requests.Clear();
            return clone;
        }
    }
}
