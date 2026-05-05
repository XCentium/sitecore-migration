using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;
using System.IO;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Tasks
{
    public sealed class BuildIndexTask
    {
        private readonly ILogger logger;

        public BuildIndexTask(ILogger<BuildIndexTask> logger)
        {
            this.logger = logger;
        }

        public async Task RunAsync(IIndexableItemRepository repository, string indexFilePath)
        {
            if (repository == null)
                throw new ArgumentNullException(nameof(repository));

            var resolvedIndexPath = string.IsNullOrWhiteSpace(indexFilePath)
                ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "source-index.pb")
                : indexFilePath;

            var writtenPath = await repository.SaveIndexAsync(resolvedIndexPath).ConfigureAwait(false);
            logger?.LogInformation("Built protobuf index at {IndexPath} from {ItemCount} source items.", writtenPath, repository.ItemCount);
        }
    }
}
