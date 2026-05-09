using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.Yaml.Source;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Yaml
{
    public sealed class YamlRepositoryProvider : IRepositoryProvider
    {
        private readonly ILogger logger;
        private readonly YamlRepositoryOptions configuredOptions;

        public YamlRepositoryProvider(ILogger logger = null, YamlRepositoryOptions options = null)
        {
            this.logger = logger;
            configuredOptions = options ?? YamlRepositoryOptions.LoadFromConfiguration();
        }

        public string Name => "yaml";

        public async Task<IItemRepository> CreateAsync(string rootPath, object options = null, CancellationToken cancellationToken = default)
        {
            return await YamlRepository.CreateAsync(rootPath, ResolveNormalizationSettings(options), LogIndexProgress, cancellationToken).ConfigureAwait(false);
        }

        public async Task<IIndexableItemRepository> CreateIndexableAsync(string rootPath, object options = null, CancellationToken cancellationToken = default)
        {
            return await YamlRepository.CreateAsync(rootPath, ResolveNormalizationSettings(options), LogIndexProgress, cancellationToken).ConfigureAwait(false);
        }

        public async Task<IItemRepository> CreateFromIndexAsync(string indexFilePath, object options = null, CancellationToken cancellationToken = default)
        {
            logger?.LogInformation("Loading item index {IndexFile}.", indexFilePath);
            return await YamlRepository.FromIndexAsync(indexFilePath, ResolveNormalizationSettings(options), cancellationToken).ConfigureAwait(false);
        }

        private FieldNormalizationSettings ResolveNormalizationSettings(object options)
        {
            if (options == null)
                return ResolveNormalizationSettings();

            if (options is YamlRepositoryOptions yamlOptions)
                return yamlOptions.FieldNormalizationSettings ?? FieldNormalizationSettings.Empty;

            throw new ArgumentException("YamlRepositoryProvider requires YamlRepositoryOptions.", nameof(options));
        }

        private FieldNormalizationSettings ResolveNormalizationSettings()
        {
            return configuredOptions?.FieldNormalizationSettings ?? FieldNormalizationSettings.Empty;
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


