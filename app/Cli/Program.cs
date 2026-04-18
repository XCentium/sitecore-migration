using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Source;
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
            services.AddTransient<ResetDatabaseTask>();
            services.AddTransient<GenerateInstructionsTask>();
            services.AddTransient<BuildIndexTask>();
            services.AddSourceProvider<YamlSourceRepositoryProvider>();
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
                CreateRestoreDatabaseCommand(services),
                CreateGenerateInstructionsCommand(services),
                CreateBuildIndexCommand(services)
            };

            return root;
        }

        private static Command CreateRestoreDatabaseCommand(IServiceProvider services)
        {
            var command = new Command("restore-db", "Drop and restore a target database.");
            command.Aliases.Add("reset-db");

            var dbOption = new Option<string>("--db")
            {
                Description = "Target database name."
            };
            dbOption.Aliases.Add("-db");
            dbOption.Aliases.Add("--db-name");
            dbOption.Required = true;

            var userOption = new Option<string>("--user")
            {
                Description = "Contained database user to create."
            };
            userOption.Aliases.Add("-u");
            userOption.Aliases.Add("--user-name");
            userOption.Required = true;

            var passwordOption = new Option<string>("--password")
            {
                Description = "Password for the contained database user."
            };
            passwordOption.Aliases.Add("-p");
            passwordOption.Aliases.Add("--user-pwd");
            passwordOption.Required = true;

            var dacpacOption = new Option<string>("--d")
            {
                Description = "Path to the dacpac or bacpac."
            };
            dacpacOption.Aliases.Add("-d");
            dacpacOption.Aliases.Add("--dacpac");
            dacpacOption.Required = true;

            var connectionStringOption = new Option<string>("--c")
            {
                Description = "Full SQL connection string for an admin SQL user with permission to drop and create databases."
            };
            connectionStringOption.Aliases.Add("-c");
            connectionStringOption.Aliases.Add("-cs");
            connectionStringOption.Aliases.Add("--cs");
            connectionStringOption.Aliases.Add("--connection-string");
            connectionStringOption.Required = true;

            var dbUserOverwriteOption = new Option<bool>("--uo")
            {
                Description = "Allow the password of an existing contained user to be updated."
            };
            dbUserOverwriteOption.Aliases.Add("-uo");
            dbUserOverwriteOption.Aliases.Add("--db-user-overwrite");
            dbUserOverwriteOption.Aliases.Add("--allow-existing-user-password-change");

            command.Add(dbOption);
            command.Add(userOption);
            command.Add(passwordOption);
            command.Add(dacpacOption);
            command.Add(connectionStringOption);
            command.Add(dbUserOverwriteOption);

            command.SetAction(async parseResult =>
            {
                var db = parseResult.GetValue(dbOption);
                var user = parseResult.GetValue(userOption);
                var password = parseResult.GetValue(passwordOption);
                var d = parseResult.GetValue(dacpacOption);
                var c = parseResult.GetValue(connectionStringOption);
                var uo = parseResult.GetValue(dbUserOverwriteOption);

                var task = services.GetRequiredService<ResetDatabaseTask>();
                await task.RunAsync(db, user, password, d, c, uo);
            });

            return command;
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
            var downloadHostOption = new Option<string>("--download-host")
            {
                Description = "Host used for blob/media URLs."
            };
            downloadHostOption.Aliases.Add("-d");
            var indexOption = new Option<string>("--index")
            {
                Description = "Optional protobuf index cache to hydrate from."
            };
            var pluginAssemblyOption = new Option<string>("--plugin-assembly")
            {
                Description = "Optional migration assembly to load for custom generator logic. If omitted, the CLI scans adjacent DLLs and a plugins folder."
            };
            pluginAssemblyOption.Aliases.Add("-a");
            var entryPointOption = new Option<string>("--entry-point")
            {
                Description = "Attributed migration method name to invoke from the plugin assembly or auto-discovered DLLs."
            };
            entryPointOption.Aliases.Add("-e");
            var providerOption = new Option<string>("--provider")
            {
                Description = "Source provider to use."
            };

            sourceOption.Aliases.Add("-s");
            outputOption.Aliases.Add("-o");
            indexOption.Aliases.Add("-i");
            providerOption.Aliases.Add("-p");

            command.Add(sourceOption);
            command.Add(outputOption);
            command.Add(downloadHostOption);
            command.Add(indexOption);
            command.Add(pluginAssemblyOption);
            command.Add(entryPointOption);
            command.Add(providerOption);

            command.SetAction(async parseResult =>
            {
                var source = parseResult.GetValue(sourceOption);
                var output = parseResult.GetValue(outputOption);
                var downloadHost = parseResult.GetValue(downloadHostOption);
                var index = parseResult.GetValue(indexOption);
                var pluginAssemblyPath = parseResult.GetValue(pluginAssemblyOption);
                var entryPoint = parseResult.GetValue(entryPointOption);
                var providerName = parseResult.GetValue(providerOption);

                var task = services.GetRequiredService<GenerateInstructionsTask>();
                var logger = services.GetRequiredService<ILogger<Program>>();
                var repository = await CreateSourceRepositoryAsync(services, providerName, source, index);
                logger.LogInformation("Loaded {ItemCount} source items from provider {Provider}.", repository.ItemCount, string.IsNullOrWhiteSpace(providerName) ? "yaml" : providerName);
                await task.RunAsync(repository, output, downloadHost, pluginAssemblyPath, entryPoint);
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
                Description = "Source provider to use."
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
                var repository = await CreateIndexableSourceRepositoryAsync(services, providerName, source);
                logger.LogInformation("Loaded {ItemCount} source items from provider {Provider}.", repository.ItemCount, string.IsNullOrWhiteSpace(providerName) ? "yaml" : providerName);
                await task.RunAsync(repository, outputFile);
            });

            return command;
        }

        private static async Task<ISourceRepository> CreateSourceRepositoryAsync(IServiceProvider services, string providerName, string sourcePath, string indexPath)
        {
            var resolvedProvider = string.IsNullOrWhiteSpace(providerName)
                ? "yaml"
                : providerName.Trim();

            var provider = services.GetRequiredService<IEnumerable<ISourceRepositoryProvider>>()
                .FirstOrDefault(item => item != null && item.Name.Equals(resolvedProvider, StringComparison.OrdinalIgnoreCase));
            if (provider == null)
                throw new NotSupportedException($"Unsupported source provider: {resolvedProvider}");

            return string.IsNullOrWhiteSpace(indexPath)
                ? await provider.CreateAsync(sourcePath).ConfigureAwait(false)
                : await provider.CreateFromIndexAsync(indexPath).ConfigureAwait(false);
        }

        private static async Task<IIndexableSourceRepository> CreateIndexableSourceRepositoryAsync(IServiceProvider services, string providerName, string sourcePath)
        {
            var resolvedProvider = string.IsNullOrWhiteSpace(providerName)
                ? "yaml"
                : providerName.Trim();

            var provider = services.GetRequiredService<IEnumerable<ISourceRepositoryProvider>>()
                .FirstOrDefault(item => item != null && item.Name.Equals(resolvedProvider, StringComparison.OrdinalIgnoreCase));
            if (provider == null)
                throw new NotSupportedException($"Unsupported source provider: {resolvedProvider}");

            return await provider.CreateIndexableAsync(sourcePath).ConfigureAwait(false);
        }
    }
}
