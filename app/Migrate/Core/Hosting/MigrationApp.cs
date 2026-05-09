using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Runtime;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Hosting
{
    public sealed class MigrationApp : IDisposable
    {
        private readonly IDisposable ownedServices;

        public MigrationApp(MigrationRuntime runtime)
            : this(runtime, null)
        {
        }

        private MigrationApp(MigrationRuntime runtime, IDisposable ownedServices)
        {
            Runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            this.ownedServices = ownedServices;
        }

        public MigrationRuntime Runtime { get; }

        public static MigrationApp Create(Action<MigrationAppOptions> configure)
        {
            var options = new MigrationAppOptions();
            configure?.Invoke(options);
            return Create(options);
        }

        public static MigrationApp Create(MigrationAppOptions options = null)
        {
            options = options ?? new MigrationAppOptions();

            var services = new ServiceCollection();
            services.AddLogging();

            if (options.LoggerFactory != null)
                services.AddSingleton(options.LoggerFactory);

            services.AddMigrationApp(options.Configuration, appOptions =>
            {
                appOptions.Providers = options.Providers;
                appOptions.ConfigureServices = options.ConfigureServices;
            });

            var provider = services.BuildServiceProvider();
            return new MigrationApp(provider.GetRequiredService<MigrationRuntime>(), provider);
        }

        public static MigrationApp CreateFromJson(
            string jsonPath,
            ILoggerFactory loggerFactory = null,
            Action<MigrationAppOptions> configure = null)
        {
            if (string.IsNullOrWhiteSpace(jsonPath))
                throw new ArgumentException("A JSON configuration path is required.", nameof(jsonPath));

            var fullPath = Path.GetFullPath(jsonPath);
            var directory = Path.GetDirectoryName(fullPath);
            var fileName = Path.GetFileName(fullPath);

            var configuration = new ConfigurationBuilder()
                .SetBasePath(directory)
                .AddJsonFile(fileName, optional: false, reloadOnChange: false)
                .Build();

            var options = new MigrationAppOptions
            {
                Configuration = configuration,
                LoggerFactory = loggerFactory
            };
            configure?.Invoke(options);

            return Create(options);
        }

        public MigrationSession CreateSession(MigrationSessionOptions options)
        {
            return Runtime.CreateSession(options);
        }

        public Task<IIndexableItemRepository> BuildIndexAsync(MigrationIndexOptions options)
        {
            return Runtime.BuildIndexAsync(options);
        }

        public Task<IItemRepository> LoadIndexAsync(MigrationIndexOptions options)
        {
            return Runtime.LoadIndexAsync(options);
        }

        public Task GenerateInstructionsAsync(MigrationGenerationOptions options, Action<IMigrationBuilder> configure)
        {
            return Runtime.GenerateInstructionsAsync(options, configure);
        }

        public Task GenerateInstructionsAsync(MigrationGenerationOptions options, Func<IMigrationBuilder, Task> configure)
        {
            return Runtime.GenerateInstructionsAsync(options, configure);
        }

        public async Task<IReadOnlyList<string>> GenerateBatchAsync(
            MigrationBatchOptions options,
            IEnumerable<MigrationBatchEntry> entries)
        {
            if (options == null)
                throw new ArgumentNullException(nameof(options));

            var resolvedEntries = ValidateEntries(entries);
            var outputFolder = string.IsNullOrWhiteSpace(options.OutputFolder)
                ? Environment.CurrentDirectory
                : Path.GetFullPath(options.OutputFolder);
            var outputPaths = BuildOutputPaths(outputFolder, resolvedEntries);

            var session = CreateSession(new MigrationSessionOptions
            {
                SourcePath = options.SourcePath,
                TargetPath = options.TargetPath,
                ProviderName = options.ProviderName,
                TargetProviderName = options.TargetProviderName
            });

            if (string.IsNullOrWhiteSpace(options.SourceIndexPath))
                await session.BuildSourceIndexAsync(options.SourceIndexOutputPath).ConfigureAwait(false);
            else
                await session.LoadSourceIndexAsync(options.SourceIndexPath).ConfigureAwait(false);

            if (HasTarget(options))
            {
                if (string.IsNullOrWhiteSpace(options.TargetIndexPath))
                    await session.BuildTargetIndexAsync(options.TargetIndexOutputPath).ConfigureAwait(false);
                else
                    await session.LoadTargetIndexAsync(options.TargetIndexPath).ConfigureAwait(false);
            }

            Directory.CreateDirectory(outputFolder);

            for (var i = 0; i < resolvedEntries.Count; i++)
            {
                await session.GenerateInstructionsAsync(new MigrationGenerationOptions
                {
                    OutputPath = outputPaths[i],
                    ProviderName = options.ProviderName,
                    TargetProviderName = options.TargetProviderName
                }, resolvedEntries[i].Configure).ConfigureAwait(false);
            }

            return outputPaths;
        }

        public void Dispose()
        {
            ownedServices?.Dispose();
        }

        private static bool HasTarget(MigrationBatchOptions options)
        {
            return !string.IsNullOrWhiteSpace(options.TargetPath)
                || !string.IsNullOrWhiteSpace(options.TargetIndexPath)
                || !string.IsNullOrWhiteSpace(options.TargetIndexOutputPath);
        }

        private static IReadOnlyList<MigrationBatchEntry> ValidateEntries(IEnumerable<MigrationBatchEntry> entries)
        {
            if (entries == null)
                throw new ArgumentNullException(nameof(entries));

            var resolvedEntries = entries.ToArray();
            if (resolvedEntries.Length == 0)
                throw new ArgumentException("At least one migration batch entry is required.", nameof(entries));

            foreach (var entry in resolvedEntries)
            {
                if (entry == null)
                    throw new ArgumentException("Migration batch entries cannot contain null values.", nameof(entries));
                if (string.IsNullOrWhiteSpace(entry.Name))
                    throw new ArgumentException("A migration batch entry name is required.", nameof(entries));
                if (entry.Configure == null)
                    throw new ArgumentException($"Migration batch entry '{entry.Name}' does not have a configurator.", nameof(entries));
            }

            return resolvedEntries;
        }

        private static IReadOnlyList<string> BuildOutputPaths(string outputFolder, IReadOnlyList<MigrationBatchEntry> entries)
        {
            var outputPaths = new List<string>(entries.Count);
            var usedFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in entries)
            {
                var outputPath = Path.Combine(outputFolder, BuildOutputFileName(entry.Name));
                if (!usedFileNames.Add(Path.GetFileNameWithoutExtension(outputPath)))
                    throw new InvalidOperationException($"Multiple migration batch entries resolve to the same output file name '{Path.GetFileName(outputPath)}'.");

                outputPaths.Add(outputPath);
            }

            return outputPaths;
        }

        private static string BuildOutputFileName(string entryName)
        {
            var invalidCharacters = Path.GetInvalidFileNameChars();
            var sanitized = new string(entryName
                .Select(character => invalidCharacters.Contains(character) ? '_' : character)
                .ToArray())
                .Trim();

            if (string.IsNullOrWhiteSpace(sanitized))
                throw new InvalidOperationException($"The migration batch entry '{entryName}' could not be converted to a valid output file name.");

            return sanitized + ".ndjson";
        }
    }
}
