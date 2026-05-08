using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Runtime
{
    public sealed class MigrationSession
    {
        private readonly MigrationRuntime runtime;
        private readonly MigrationSessionOptions sessionOptions;
        private IItemRepository sourceRepository;
        private IItemRepository targetRepository;

        internal MigrationSession(MigrationRuntime runtime, MigrationSessionOptions options)
        {
            this.runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            sessionOptions = options ?? new MigrationSessionOptions();
        }

        public async Task<IIndexableItemRepository> BuildSourceIndexAsync(string outputPath = null)
        {
            sourceRepository = await runtime.BuildIndexAsync(new MigrationIndexOptions
            {
                SourcePath = sessionOptions.SourcePath,
                OutputPath = outputPath,
                ProviderName = sessionOptions.ProviderName,
                NormalizationSettings = sessionOptions.NormalizationSettings
            }).ConfigureAwait(false);

            return sourceRepository as IIndexableItemRepository;
        }

        public async Task<IItemRepository> LoadSourceIndexAsync(string indexPath)
        {
            sourceRepository = await runtime.LoadIndexAsync(new MigrationIndexOptions
            {
                IndexPath = indexPath,
                ProviderName = sessionOptions.ProviderName,
                NormalizationSettings = sessionOptions.NormalizationSettings
            }).ConfigureAwait(false);

            return sourceRepository;
        }

        public async Task<IIndexableItemRepository> BuildTargetIndexAsync(string outputPath = null)
        {
            targetRepository = await runtime.BuildIndexAsync(new MigrationIndexOptions
            {
                SourcePath = sessionOptions.TargetPath,
                OutputPath = outputPath,
                ProviderName = ResolveTargetProviderName(),
                NormalizationSettings = sessionOptions.NormalizationSettings
            }).ConfigureAwait(false);

            return targetRepository as IIndexableItemRepository;
        }

        public async Task<IItemRepository> LoadTargetIndexAsync(string indexPath)
        {
            targetRepository = await runtime.LoadIndexAsync(new MigrationIndexOptions
            {
                IndexPath = indexPath,
                ProviderName = ResolveTargetProviderName(),
                NormalizationSettings = sessionOptions.NormalizationSettings
            }).ConfigureAwait(false);

            return targetRepository;
        }

        public async Task GenerateInstructionsAsync(MigrationGenerationOptions options, Action<IMigrationBuilder> configure)
        {
            if (configure == null)
                throw new ArgumentNullException(nameof(configure));

            options = MergeGenerationOptions(options);
            options.SourceRepository = ResolveSourceRepository(options);
            options.TargetRepository = ResolveTargetRepository(options);
            options.SourcePath = null;
            options.IndexPath = null;
            options.TargetPath = null;
            options.TargetIndexPath = null;
            await runtime.GenerateInstructionsAsync(options, configure).ConfigureAwait(false);
        }

        public async Task GenerateInstructionsAsync(MigrationGenerationOptions options, Func<IMigrationBuilder, Task> configure)
        {
            if (configure == null)
                throw new ArgumentNullException(nameof(configure));

            options = MergeGenerationOptions(options);
            options.SourceRepository = ResolveSourceRepository(options);
            options.TargetRepository = ResolveTargetRepository(options);
            options.SourcePath = null;
            options.IndexPath = null;
            options.TargetPath = null;
            options.TargetIndexPath = null;
            await runtime.GenerateInstructionsAsync(options, configure).ConfigureAwait(false);
        }

        private MigrationGenerationOptions MergeGenerationOptions(MigrationGenerationOptions options)
        {
            var merged = options ?? new MigrationGenerationOptions();

            if (string.IsNullOrWhiteSpace(merged.ProviderName))
                merged.ProviderName = sessionOptions.ProviderName;

            if (string.IsNullOrWhiteSpace(merged.TargetProviderName))
                merged.TargetProviderName = sessionOptions.TargetProviderName;

            if (merged.NormalizationSettings == null)
                merged.NormalizationSettings = sessionOptions.NormalizationSettings;

            return merged;
        }

        private IItemRepository ResolveSourceRepository(MigrationGenerationOptions options)
        {
            if (options?.SourceRepository != null)
            {
                sourceRepository = options.SourceRepository;
                return options.SourceRepository;
            }

            if (sourceRepository != null)
                return sourceRepository;

            throw new InvalidOperationException("Source repository has not been loaded. Call BuildSourceIndexAsync or LoadSourceIndexAsync before generating instructions.");
        }

        private IItemRepository ResolveTargetRepository(MigrationGenerationOptions options)
        {
            if (options?.TargetRepository != null)
            {
                targetRepository = options.TargetRepository;
                return options.TargetRepository;
            }

            if (targetRepository != null)
                return targetRepository;

            if (!string.IsNullOrWhiteSpace(sessionOptions.TargetPath) ||
                !string.IsNullOrWhiteSpace(sessionOptions.TargetProviderName))
            {
                throw new InvalidOperationException("Target repository has not been loaded. Call BuildTargetIndexAsync or LoadTargetIndexAsync before generating instructions that require a target repository.");
            }

            return null;
        }

        private string ResolveTargetProviderName()
        {
            return string.IsNullOrWhiteSpace(sessionOptions.TargetProviderName)
                ? sessionOptions.ProviderName
                : sessionOptions.TargetProviderName;
        }
    }
}
