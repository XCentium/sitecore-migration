using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Nevnet.Sitecore.Migration.Hosting;
using Nevnet.Sitecore.Migration.Runtime;
using System;
using System.Collections.Generic;
using System.IO;
using System.CommandLine;
using System.Linq;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Runtime.Plugins;

namespace Nevnet.Sitecore.Migration.Cli
{
    internal class Program
    {
        static async Task<int> Main(string[] args)
        {
            args ??= Array.Empty<string>();
            args = NormalizeArguments(args);

            using var host = CreateHostBuilder(args).Build();

            var app = host.Services.GetRequiredService<MigrationApp>();
            var root = CreateRootCommand(app);
            var parseResult = root.Parse(args.Length == 0 ? new[] { "--help" } : args);

            return await parseResult.InvokeAsync();
        }

        internal static IHostBuilder CreateHostBuilder(string[] args)
        {
            return Host.CreateDefaultBuilder(args ?? Array.Empty<string>())
                .UseContentRoot(AppContext.BaseDirectory)
                .ConfigureServices((context, services) =>
                {
                    services.AddMigrationApp(context.Configuration);
                });
        }

        private static RootCommand CreateRootCommand(MigrationApp app)
        {
            var root = new RootCommand("Sitecore migration utility.")
            {
                CreateGenerateInstructionsCommand(app),
                CreateBuildIndexCommand(app)
            };

            return root;
        }

        private static Command CreateGenerateInstructionsCommand(MigrationApp app)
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

                var batchEntries = resolvedEntryPoints
                    .Select(entryPoint => new MigrationBatchEntry(entryPoint.Name, entryPoint.Configure))
                    .ToArray();

                await app.GenerateBatchAsync(new MigrationBatchOptions
                {
                    SourcePath = parseResult.GetValue(sourceOption),
                    SourceIndexPath = parseResult.GetValue(indexOption),
                    TargetPath = targetPath,
                    TargetIndexPath = targetIndexPath,
                    ProviderName = providerName,
                    TargetProviderName = targetProviderName,
                    OutputFolder = outputFolder
                }, batchEntries).ConfigureAwait(false);
            });

            return command;
        }

        internal static IReadOnlyList<string> NormalizeEntryPoints(IEnumerable<string> entryPoints)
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

        internal static string[] NormalizeArguments(string[] args)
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

        private static Command CreateBuildIndexCommand(MigrationApp app)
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

                var providerName = parseResult.GetValue(providerOption);

                var options = new MigrationIndexOptions
                {
                    SourcePath = parseResult.GetValue(sourceOption),
                    OutputPath = Path.GetFullPath(outputPath),
                    ProviderName = providerName
                };

                await app.BuildIndexAsync(options).ConfigureAwait(false);
            });

            return command;
        }
    }
}

