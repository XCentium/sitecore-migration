using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.Tasks;
using Nevnet.Sitecore.Migration.Yaml;
using System;
using System.Collections.Generic;
using System.CommandLine;
using System.Linq;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Cli
{
    internal class Program
    {
        static async Task<int> Main(string[] args)
        {
            args ??= Array.Empty<string>();

            var services = new ServiceCollection();
            services.AddLogging(builder => builder.AddConsole());
            services.AddSingleton(FieldNormalizationSettingsLoader.Load());
            services.AddTransient<GenerateInstructionsTask>();
            services.AddTransient<BuildIndexTask>();
            services.AddItemProvider<YamlItemRepositoryProvider>();
            services.AddSingleton(CreateRootCommand);

            using var provider = services.BuildServiceProvider();
            var root = provider.GetRequiredService<RootCommand>();
            var parseResult = root.Parse(args.Length == 0 ? new[] { "--help" } : args);

            return await parseResult.InvokeAsync();
        }

        private static RootCommand CreateRootCommand(IServiceProvider services)
        {
            var root = new RootCommand("Sitecore migration utility.")
            {
                CreateGenerateInstructionsCommand(services),
                CreateBuildIndexCommand(services)
            };

            return root;
        }

        private static Command CreateGenerateInstructionsCommand(IServiceProvider services)
        {
            var command = new Command("generate-instructions", "Generate migration NDJSON from the YAML source set.");
            command.Aliases.Add("generate");

            var sourceOption = new Option<string>("--source")
            {
                Description = "YAML source set root.",
                Required = true
            };
            var outputOption = new Option<string>("--output")
            {
                Description = "NDJSON output file.",
                Required = true
            };
            var indexOption = new Option<string>("--index")
            {
                Description = "Optional protobuf index cache to hydrate from."
            };
            var targetOption = new Option<string>("--target")
            {
                Description = "Optional target YAML corpus root."
            };
            var targetIndexOption = new Option<string>("--target-index")
            {
                Description = "Optional target protobuf index cache to hydrate from."
            };
            var pluginAssemblyOption = new Option<string>("--plugin-assembly")
            {
                Description = "Optional migration assembly to load for custom generator logic. If omitted, the CLI scans adjacent DLLs and a plugins folder."
            };
            pluginAssemblyOption.Aliases.Add("-a");
            var entryPointOption = new Option<string>("--entry-point")
            {
                Description = "Attributed migration method name to invoke from the plugin assembly.",
                Required = true
            };
            entryPointOption.Aliases.Add("-e");
            var providerOption = new Option<string>("--provider")
            {
                Description = "Item provider to use."
            };
            var targetProviderOption = new Option<string>("--target-provider")
            {
                Description = "Optional target item provider to use. Defaults to --provider."
            };

            sourceOption.Aliases.Add("-s");
            outputOption.Aliases.Add("-o");
            indexOption.Aliases.Add("-i");
            providerOption.Aliases.Add("-p");

            command.Add(sourceOption);
            command.Add(outputOption);
            command.Add(indexOption);
            command.Add(targetOption);
            command.Add(targetIndexOption);
            command.Add(pluginAssemblyOption);
            command.Add(entryPointOption);
            command.Add(providerOption);
            command.Add(targetProviderOption);

            command.SetAction(async parseResult =>
            {
                var source = parseResult.GetValue(sourceOption);
                var output = parseResult.GetValue(outputOption);
                var index = parseResult.GetValue(indexOption);
                var target = parseResult.GetValue(targetOption);
                var targetIndex = parseResult.GetValue(targetIndexOption);
                var pluginAssemblyPath = parseResult.GetValue(pluginAssemblyOption);
                var entryPoint = parseResult.GetValue(entryPointOption);
                var providerName = parseResult.GetValue(providerOption);
                var targetProviderName = parseResult.GetValue(targetProviderOption);

                var task = services.GetRequiredService<GenerateInstructionsTask>();
                var logger = services.GetRequiredService<ILogger<Program>>();
                logger.LogInformation("Loading source repository from {Source}.", source);
                var repository = await CreateItemRepositoryAsync(services, providerName, source, index);
                logger.LogInformation("Loaded {ItemCount} source items from provider {Provider}.", repository.ItemCount, string.IsNullOrWhiteSpace(providerName) ? "yaml" : providerName);

                IItemRepository targetRepository = null;
                if (!string.IsNullOrWhiteSpace(target) || !string.IsNullOrWhiteSpace(targetIndex))
                {
                    var resolvedTargetProvider = string.IsNullOrWhiteSpace(targetProviderName) ? providerName : targetProviderName;
                    logger.LogInformation("Loading target repository from {Target}.", string.IsNullOrWhiteSpace(targetIndex) ? target : targetIndex);
                    targetRepository = await CreateItemRepositoryAsync(services, resolvedTargetProvider, target, targetIndex);
                    logger.LogInformation("Loaded {ItemCount} target items from provider {Provider}.", targetRepository.ItemCount, string.IsNullOrWhiteSpace(resolvedTargetProvider) ? "yaml" : resolvedTargetProvider);
                }

                await task.RunAsync(repository, output, pluginAssemblyPath, entryPoint, targetRepository);
            });

            return command;
        }

        private static Command CreateBuildIndexCommand(IServiceProvider services)
        {
            var command = new Command("build-index", "Build a protobuf lookup cache from the YAML source set.");
            command.Aliases.Add("build");

            var sourceOption = new Option<string>("--source")
            {
                Description = "YAML source set root.",
                Required = true
            };
            var outputOption = new Option<string>("--output")
            {
                Description = "Protobuf index output file.",
                Required = true
            };
            var providerOption = new Option<string>("--provider")
            {
                Description = "Item provider to use."
            };
            var targetProviderOption = new Option<string>("--target-provider")
            {
                Description = "Optional target item provider to use. Defaults to --provider."
            };

            sourceOption.Aliases.Add("-s");
            outputOption.Aliases.Add("-o");
            providerOption.Aliases.Add("-p");

            command.Add(sourceOption);
            command.Add(outputOption);
            command.Add(providerOption);

            command.SetAction(async parseResult =>
            {
                var source = parseResult.GetValue(sourceOption);
                var outputFile = parseResult.GetValue(outputOption);
                var providerName = parseResult.GetValue(providerOption);

                var task = services.GetRequiredService<BuildIndexTask>();
                var logger = services.GetRequiredService<ILogger<Program>>();
                logger.LogInformation("Loading source repository from {Source} to build index.", source);
                var repository = await CreateIndexableItemRepositoryAsync(services, providerName, source);
                logger.LogInformation("Loaded {ItemCount} source items from provider {Provider}.", repository.ItemCount, string.IsNullOrWhiteSpace(providerName) ? "yaml" : providerName);
                await task.RunAsync(repository, outputFile);
            });

            return command;
        }

        private static async Task<IItemRepository> CreateItemRepositoryAsync(IServiceProvider services, string providerName, string sourcePath, string indexPath)
        {
            var resolvedProvider = string.IsNullOrWhiteSpace(providerName)
                ? "yaml"
                : providerName.Trim();

            var provider = services.GetRequiredService<IEnumerable<IItemRepositoryProvider>>()
                .FirstOrDefault(item => item != null && item.Name.Equals(resolvedProvider, StringComparison.OrdinalIgnoreCase));
            if (provider == null)
                throw new NotSupportedException($"Unsupported item provider: {resolvedProvider}");

            var normalizationSettings = services.GetRequiredService<FieldNormalizationSettings>();
            return string.IsNullOrWhiteSpace(indexPath)
                ? await provider.CreateAsync(sourcePath, normalizationSettings).ConfigureAwait(false)
                : await provider.CreateFromIndexAsync(indexPath, normalizationSettings).ConfigureAwait(false);
        }

        private static async Task<IIndexableItemRepository> CreateIndexableItemRepositoryAsync(IServiceProvider services, string providerName, string sourcePath)
        {
            var resolvedProvider = string.IsNullOrWhiteSpace(providerName)
                ? "yaml"
                : providerName.Trim();

            var provider = services.GetRequiredService<IEnumerable<IItemRepositoryProvider>>()
                .FirstOrDefault(item => item != null && item.Name.Equals(resolvedProvider, StringComparison.OrdinalIgnoreCase));
            if (provider == null)
                throw new NotSupportedException($"Unsupported item provider: {resolvedProvider}");

            return await provider.CreateIndexableAsync(sourcePath).ConfigureAwait(false);
        }
    }
}
