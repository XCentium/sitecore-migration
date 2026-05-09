using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;
using System.IO;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Runtime.Tasks
{
    public sealed class BuildIndexTask
    {
        private readonly ILogger logger;

        public BuildIndexTask(ILogger logger = null)
        {
            this.logger = logger;
        }

        public async Task<IIndexableItemRepository> RunAsync(IIndexableItemRepository repository, string indexFilePath = null)
        {
            if (repository == null)
                throw new ArgumentNullException(nameof(repository));

            if (string.IsNullOrWhiteSpace(indexFilePath))
            {
                logger?.LogInformation("Built protobuf index in memory from {ItemCount} source items.", repository.ItemCount);
                return repository;
            }

            var writtenPath = await repository.SaveIndexAsync(indexFilePath).ConfigureAwait(false);
            logger?.LogInformation("Built protobuf index at {IndexPath} from {ItemCount} source items.", writtenPath, repository.ItemCount);
            return repository;
        }
    }
}
