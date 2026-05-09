using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.Tasks;
using Nevnet.Sitecore.Migration.Yaml;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Runtime
{
    public sealed class MigrationRuntime
    {
        private readonly IReadOnlyDictionary<string, IRepositoryProvider> providers;
        private readonly ILogger logger;

        public MigrationRuntime() : this(null, null)
        {
        }

        public MigrationRuntime(ILogger logger) : this(logger, null)
        {
        }

        public MigrationRuntime(IEnumerable<IRepositoryProvider> providers) : this(null, providers)
        {
        }

        public MigrationRuntime(ILogger logger, IEnumerable<IRepositoryProvider> providers)
        {
            this.logger = logger;
            var providerMap = new Dictionary<string, IRepositoryProvider>(StringComparer.OrdinalIgnoreCase);
            AddProvider(providerMap, new YamlRepositoryProvider(logger));

            if (providers != null)
            {
                foreach (var provider in providers)
                    AddProvider(providerMap, provider);
            }

            this.providers = providerMap;
        }

        public MigrationSession CreateSession(MigrationSessionOptions options)
        {
            return new MigrationSession(this, options);
        }

        public Task GenerateInstructionsAsync(MigrationGenerationOptions options, Action<IMigrationBuilder> configure)
        {
            if (configure == null)
                throw new ArgumentNullException(nameof(configure));

            return GenerateInstructionsAsync(options, builder =>
            {
                configure(builder);
                return Task.CompletedTask;
            });
        }

        public async Task GenerateInstructionsAsync(MigrationGenerationOptions options, Func<IMigrationBuilder, Task> configure)
        {
            ValidateGenerationOptions(options, configure);
            var sourceRepository = options.SourceRepository ?? await CreateRepositoryAsync(
                options.ProviderName,
                options.SourcePath,
                options.IndexPath,
                null).ConfigureAwait(false);

            IItemRepository targetRepository = null;
            if (options.TargetRepository != null)
            {
                targetRepository = options.TargetRepository;
            }
            else if (!string.IsNullOrWhiteSpace(options.TargetPath) || !string.IsNullOrWhiteSpace(options.TargetIndexPath))
            {
                var targetProviderName = string.IsNullOrWhiteSpace(options.TargetProviderName)
                    ? options.ProviderName
                    : options.TargetProviderName;
                targetRepository = await CreateRepositoryAsync(
                    targetProviderName,
                    options.TargetPath,
                    options.TargetIndexPath,
                    null).ConfigureAwait(false);
            }

            var task = new GenerateInstructionsTask(logger);
            await task.RunAsync(sourceRepository, options.OutputPath, configure, targetRepository).ConfigureAwait(false);
        }

        public async Task<IIndexableItemRepository> BuildIndexAsync(MigrationIndexOptions options)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));

            ValidateRequiredPath(options.SourcePath, nameof(options.SourcePath), "A source path is required.");

            var provider = ResolveProvider(options.ProviderName);
            var repository = await provider.CreateIndexableAsync(options.SourcePath).ConfigureAwait(false);
            var task = new BuildIndexTask(logger);
            return await task.RunAsync(repository, options.OutputPath).ConfigureAwait(false);
        }

        public async Task<IItemRepository> LoadIndexAsync(MigrationIndexOptions options)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));

            ValidateRequiredPath(options.IndexPath, nameof(options.IndexPath), "An index path is required.");

            var provider = ResolveProvider(options.ProviderName);
            return await provider.CreateFromIndexAsync(options.IndexPath).ConfigureAwait(false);
        }

        private static void ValidateGenerationOptions(MigrationGenerationOptions options, Func<IMigrationBuilder, Task> configure)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));

            if (configure == null)
                throw new ArgumentNullException(nameof(configure));

            ValidateRequiredPath(options.OutputPath, nameof(options.OutputPath), "An output path is required.");
        }

        private static void ValidateRequiredPath(string value, string parameterName, string message)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException(message, parameterName);
        }

        internal async Task<IItemRepository> CreateRepositoryAsync(string providerName, string sourcePath, string indexPath, object providerOptions)
        {
            var provider = ResolveProvider(providerName);
            return string.IsNullOrWhiteSpace(indexPath)
                ? await provider.CreateAsync(sourcePath, providerOptions).ConfigureAwait(false)
                : await provider.CreateFromIndexAsync(indexPath, providerOptions).ConfigureAwait(false);
        }

        internal IRepositoryProvider ResolveProvider(string providerName)
        {
            var resolvedProvider = ResolveProviderName(providerName);

            if (providers.TryGetValue(resolvedProvider, out var provider))
                return provider;

            throw new NotSupportedException($"Unsupported item provider: {resolvedProvider}");
        }

        private static string ResolveProviderName(string providerName)
        {
            return string.IsNullOrWhiteSpace(providerName)
                ? "yaml"
                : providerName.Trim();
        }

        private static void AddProvider(Dictionary<string, IRepositoryProvider> providerMap, IRepositoryProvider provider)
        {
            if (provider == null || string.IsNullOrWhiteSpace(provider.Name))
                return;

            providerMap[provider.Name.Trim()] = provider;
        }
    }
}


