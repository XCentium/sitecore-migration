using Microsoft.Extensions.DependencyInjection;
using Nevnet.Sitecore.Migration.Plugins;
using Nevnet.Sitecore.Migration.Runtime;
using Nevnet.Sitecore.Migration.Sdk.Source;
using System;
using System.Collections.Generic;
using System.IO;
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
            args = NormalizeArguments(args);

            var services = new ServiceCollection()
                .AddMigrationDefaults(FieldNormalizationSettingsLoader.Load())
                .AddMigrationLogging()
                .AddYamlMigrationProvider()
                .AddMigrationRuntime();

            using var serviceProvider = services.BuildServiceProvider();

            var runtime = serviceProvider.GetRequiredService<MigrationRuntime>();
            var normalizationSettings = serviceProvider.GetRequiredService<FieldNormalizationSettings>();
            var root = CreateRootCommand(runtime, normalizationSettings);
            var parseResult = root.Parse(args.Length == 0 ? new[] { "--help" } : args);

            return await parseResult.InvokeAsync();
        }

        private static RootCommand CreateRootCommand(MigrationRuntime runtime, FieldNormalizationSettings normalizationSettings)
        {
            var root = new RootCommand("Sitecore migration utility.")
            {
                CreateGenerateInstructionsCommand(runtime, normalizationSettings),
                CreateBuildIndexCommand(runtime, normalizationSettings)
            };

            return root;
        }

        private static Command CreateGenerateInstructionsCommand(MigrationRuntime runtime, FieldNormalizationSettings normalizationSettings)
        {
            var command = new Command("generate-instructions", "Generate migration NDJSON batches from the YAML source set.");
            command.Aliases.Add("generate");

            var sourceOption = new Option<string>("--source")
            {
                Description = "YAML source set root.",
                Required = true
            };
            var outputFolderOption = new Option<string>("--output-folder")
            {
                Description = "Output folder for generated NDJSON files. Defaults to the current working directory."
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
            var entryPointOption = new Option<string[]>("--entry-point")
            {
                Description = "Attributed migration method name to invoke from the plugin assembly. Repeat this option or pass comma-delimited names.",
                Required = true
            };
            entryPointOption.Arity = ArgumentArity.OneOrMore;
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
            outputFolderOption.Aliases.Add("-o");
            indexOption.Aliases.Add("-i");
            targetOption.Aliases.Add("-t");
            targetIndexOption.Aliases.Add("-ti");
            providerOption.Aliases.Add("-p");
            targetProviderOption.Aliases.Add("-tp");

            command.Add(sourceOption);
            command.Add(outputFolderOption);
            command.Add(indexOption);
            command.Add(targetOption);
            command.Add(targetIndexOption);
            command.Add(pluginAssemblyOption);
            command.Add(entryPointOption);
            command.Add(providerOption);
            command.Add(targetProviderOption);

            command.SetAction(async parseResult =>
            {
                var outputFolder = Path.GetFullPath(parseResult.GetValue(outputFolderOption) ?? Environment.CurrentDirectory);
                var providerName = parseResult.GetValue(providerOption);
                var targetPath = parseResult.GetValue(targetOption);
                var targetIndexPath = parseResult.GetValue(targetIndexOption);
                var targetProviderName = parseResult.GetValue(targetProviderOption);
                var pluginAssemblyPath = parseResult.GetValue(pluginAssemblyOption);
                var entryPoints = parseResult.GetValue(entryPointOption) ?? Array.Empty<string>();
                var resolvedEntryPoints = await MigrationPluginInvoker.ResolveManyAsync(
                    pluginAssemblyPath,
                    NormalizeEntryPoints(entryPoints)).ConfigureAwait(false);

                var session = runtime.CreateSession(new MigrationSessionOptions
                {
                    SourcePath = parseResult.GetValue(sourceOption),
                    TargetPath = targetPath,
                    ProviderName = providerName,
                    TargetProviderName = targetProviderName,
                    NormalizationSettings = normalizationSettings
                });

                var sourceIndexPath = parseResult.GetValue(indexOption);
                if (string.IsNullOrWhiteSpace(sourceIndexPath))
                    await session.BuildSourceIndexAsync().ConfigureAwait(false);
                else
                    await session.LoadSourceIndexAsync(sourceIndexPath).ConfigureAwait(false);

                if (!string.IsNullOrWhiteSpace(targetPath) || !string.IsNullOrWhiteSpace(targetIndexPath))
                {
                    if (string.IsNullOrWhiteSpace(targetIndexPath))
                        await session.BuildTargetIndexAsync().ConfigureAwait(false);
                    else
                        await session.LoadTargetIndexAsync(targetIndexPath).ConfigureAwait(false);
                }

                Directory.CreateDirectory(outputFolder);

                var usedFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var entryPoint in resolvedEntryPoints)
                {
                    var outputPath = Path.Combine(outputFolder, BuildOutputFileName(entryPoint.Name));
                    if (!usedFileNames.Add(Path.GetFileNameWithoutExtension(outputPath)))
                        throw new InvalidOperationException($"Multiple migration entry points resolve to the same output file name '{Path.GetFileName(outputPath)}'.");

                    var options = new MigrationGenerationOptions
                    {
                        OutputPath = outputPath,
                        IndexPath = null,
                        TargetPath = targetPath,
                        TargetIndexPath = targetIndexPath,
                        ProviderName = providerName,
                        TargetProviderName = targetProviderName,
                        NormalizationSettings = normalizationSettings
                    };

                    await session.GenerateInstructionsAsync(options, entryPoint.Configure).ConfigureAwait(false);
                }
            });

            return command;
        }

        private static string BuildOutputFileName(string entryPointName)
        {
            if (string.IsNullOrWhiteSpace(entryPointName))
                throw new InvalidOperationException("A migration entry point name is required.");

            var sanitized = new string(entryPointName
                .Select(character => Path.GetInvalidFileNameChars().Contains(character) ? '_' : character)
                .ToArray())
                .Trim();

            if (string.IsNullOrWhiteSpace(sanitized))
                throw new InvalidOperationException($"The migration entry point '{entryPointName}' could not be converted to a valid output file name.");

            return sanitized + ".ndjson";
        }

        private static IReadOnlyList<string> NormalizeEntryPoints(IEnumerable<string> entryPoints)
        {
            if (entryPoints == null)
                return Array.Empty<string>();

            var normalized = new List<string>();
            foreach (var entryPointGroup in entryPoints)
            {
                if (string.IsNullOrWhiteSpace(entryPointGroup))
                    continue;

                var parts = entryPointGroup.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var part in parts)
                {
                    var trimmed = part.Trim();
                    if (!string.IsNullOrWhiteSpace(trimmed))
                        normalized.Add(trimmed);
                }
            }

            return normalized;
        }

        private static string[] NormalizeArguments(string[] args)
        {
            if (args == null || args.Length == 0)
                return Array.Empty<string>();

            var normalized = new List<string>(args.Length);
            for (var i = 0; i < args.Length; i++)
            {
                var current = args[i];
                if (!IsEntryPointOption(current))
                {
                    normalized.Add(current);
                    continue;
                }

                normalized.Add(current);
                if (i == args.Length - 1)
                    continue;

                var entryPointValues = new List<string>();
                while (i + 1 < args.Length && !IsOptionToken(args[i + 1]))
                {
                    entryPointValues.Add(args[++i]);
                }

                if (entryPointValues.Count > 0)
                    normalized.Add(string.Join(" ", entryPointValues));
            }

            return normalized.ToArray();
        }

        private static bool IsEntryPointOption(string token)
        {
            return string.Equals(token, "-e", StringComparison.OrdinalIgnoreCase)
                || string.Equals(token, "--entry-point", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsOptionToken(string token)
        {
            return !string.IsNullOrWhiteSpace(token) && token.StartsWith("-", StringComparison.Ordinal);
        }

        private static Command CreateBuildIndexCommand(MigrationRuntime runtime, FieldNormalizationSettings normalizationSettings)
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
                Description = "Protobuf index output file. Defaults to source-index.pb in the current working directory."
            };
            var providerOption = new Option<string>("--provider")
            {
                Description = "Item provider to use."
            };

            sourceOption.Aliases.Add("-s");
            outputOption.Aliases.Add("-o");
            providerOption.Aliases.Add("-p");

            command.Add(sourceOption);
            command.Add(outputOption);
            command.Add(providerOption);

            command.SetAction(async parseResult =>
            {
                var outputPath = parseResult.GetValue(outputOption);
                if (string.IsNullOrWhiteSpace(outputPath))
                    outputPath = Path.Combine(Environment.CurrentDirectory, "source-index.pb");

                var options = new MigrationIndexOptions
                {
                    SourcePath = parseResult.GetValue(sourceOption),
                    OutputPath = Path.GetFullPath(outputPath),
                    ProviderName = parseResult.GetValue(providerOption),
                    NormalizationSettings = normalizationSettings
                };

                await runtime.BuildIndexAsync(options).ConfigureAwait(false);
            });

            return command;
        }
    }
}
