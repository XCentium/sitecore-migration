using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.Yaml.Source;
using System.Threading;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Yaml
{
    public sealed class YamlItemRepositoryProvider : IItemRepositoryProvider
    {
        private readonly ILogger<YamlItemRepositoryProvider> logger;

        public YamlItemRepositoryProvider(ILogger<YamlItemRepositoryProvider> logger = null)
        {
            this.logger = logger;
        }

        public string Name => "yaml";

        public async Task<IItemRepository> CreateAsync(string rootPath, FieldNormalizationSettings normalizationSettings = null, CancellationToken cancellationToken = default)
        {
            return await YamlItemRepository.CreateAsync(rootPath, normalizationSettings, LogIndexProgress, cancellationToken).ConfigureAwait(false);
        }

        public async Task<IIndexableItemRepository> CreateIndexableAsync(string rootPath, CancellationToken cancellationToken = default)
        {
            return await YamlItemRepository.CreateAsync(rootPath, null, LogIndexProgress, cancellationToken).ConfigureAwait(false);
        }

        public async Task<IItemRepository> CreateFromIndexAsync(string indexFilePath, FieldNormalizationSettings normalizationSettings = null, CancellationToken cancellationToken = default)
        {
            logger?.LogInformation("Loading item index {IndexFile}.", indexFilePath);
            return await YamlItemRepository.FromIndexAsync(indexFilePath, normalizationSettings, cancellationToken).ConfigureAwait(false);
        }

        private void LogIndexProgress(int processed, int total)
        {
            if (processed == total)
            {
                logger?.LogInformation("Indexed {Processed}/{Total} YAML item file(s).", processed, total);
                return;
            }

            logger?.LogInformation("Indexing YAML item files: {Processed}/{Total}.", processed, total);
        }
    }
}
