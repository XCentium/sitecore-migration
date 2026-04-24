using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Source;
using Nevnet.Sitecore.Migration.Yaml.Source;
using System.Threading;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Yaml
{
    public sealed class YamlSourceRepositoryProvider : ISourceRepositoryProvider
    {
        private readonly ILogger<YamlSourceRepositoryProvider> logger;

        public YamlSourceRepositoryProvider(ILogger<YamlSourceRepositoryProvider> logger = null)
        {
            this.logger = logger;
        }

        public string Name => "yaml";

        public async Task<ISourceRepository> CreateAsync(string rootPath, FieldNormalizationSettings normalizationSettings = null, CancellationToken cancellationToken = default)
        {
            return await YamlSourceRepository.CreateAsync(rootPath, normalizationSettings, LogIndexProgress, cancellationToken).ConfigureAwait(false);
        }

        public async Task<IIndexableSourceRepository> CreateIndexableAsync(string rootPath, CancellationToken cancellationToken = default)
        {
            return await YamlSourceRepository.CreateAsync(rootPath, null, LogIndexProgress, cancellationToken).ConfigureAwait(false);
        }

        public async Task<ISourceRepository> CreateFromIndexAsync(string indexFilePath, FieldNormalizationSettings normalizationSettings = null, CancellationToken cancellationToken = default)
        {
            logger?.LogInformation("Loading source index {IndexFile}.", indexFilePath);
            return await YamlSourceRepository.FromIndexAsync(indexFilePath, normalizationSettings, cancellationToken).ConfigureAwait(false);
        }

        private void LogIndexProgress(int processed, int total)
        {
            if (processed == total)
            {
                logger?.LogInformation("Indexed {Processed}/{Total} YAML source file(s).", processed, total);
                return;
            }

            logger?.LogInformation("Indexing YAML source files: {Processed}/{Total}.", processed, total);
        }
    }
}
