using System;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Database;
using Nevnet.Sitecore.Migration.Instructions;
using Nevnet.Sitecore.Migration.Source;
using System.CommandLine;

namespace Nevnet.Sitecore.Migration
{
    internal class Program
    {
        static async Task<int> Main(string[] args)
        {
            args = args ?? Array.Empty<string>();

            var root = CreateRootCommand();
            var parseResult = root.Parse(args.Length == 0 ? new[] { "--help" } : args, new ParserConfiguration());
            return await parseResult.InvokeAsync(new InvocationConfiguration());
        }

        private static RootCommand CreateRootCommand()
        {
            var root = new RootCommand("Sitecore migration utility.");

            root.Add(CreateRestoreDatabaseCommand());
            root.Add(CreateGenerateInstructionsCommand());
            root.Add(CreateBuildIndexCommand());

            return root;
        }

        private static Command CreateRestoreDatabaseCommand()
        {
            var command = new Command("restore-db", "Drop and restore a target database.");
            command.Aliases.Add("reset-db");

            var dbOption = new Option<string>("--db");
            dbOption.Description = "Target database name.";
            dbOption.Aliases.Add("-db");
            dbOption.Aliases.Add("--db-name");
            dbOption.Required = true;

            var userOption = new Option<string>("--user");
            userOption.Description = "Contained database user to create.";
            userOption.Aliases.Add("-u");
            userOption.Aliases.Add("--user-name");
            userOption.Required = true;

            var passwordOption = new Option<string>("--password");
            passwordOption.Description = "Password for the contained database user.";
            passwordOption.Aliases.Add("-p");
            passwordOption.Aliases.Add("--user-pwd");
            passwordOption.Required = true;

            var dacpacOption = new Option<string>("--d");
            dacpacOption.Description = "Path to the dacpac or bacpac.";
            dacpacOption.Aliases.Add("-d");
            dacpacOption.Aliases.Add("--dacpac");
            dacpacOption.Required = true;

            var connectionStringOption = new Option<string>("--c");
            connectionStringOption.Description = "Full SQL connection string for an admin SQL user with permission to drop and create databases.";
            connectionStringOption.Aliases.Add("-c");
            connectionStringOption.Aliases.Add("-cs");
            connectionStringOption.Aliases.Add("--cs");
            connectionStringOption.Aliases.Add("--connection-string");
            connectionStringOption.Required = true;

            var dbUserOverwriteOption = new Option<bool>("--uo");
            dbUserOverwriteOption.Description = "Allow the password of an existing contained user to be updated.";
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

                await ResetDatabaseTask.Run(db, user, password, d, c, uo);
            });

            return command;
        }

        private static Command CreateGenerateInstructionsCommand()
        {
            var command = new Command("generate-instructions", "Generate migration NDJSON from the YAML source set.");
            command.Aliases.Add("generate");

            var sourceOption = new Option<string>("--source");
            sourceOption.Description = "YAML source set root.";
            sourceOption.Required = true;
            var outputOption = new Option<string>("--output");
            outputOption.Description = "NDJSON output file.";
            outputOption.Required = true;
            var downloadHostOption = new Option<string>("--download-host");
            downloadHostOption.Description = "Host used for blob/media URLs.";
            downloadHostOption.Aliases.Add("-d");
            var indexOption = new Option<string>("--index");
            indexOption.Description = "Optional protobuf index cache to hydrate from.";

            sourceOption.Aliases.Add("-s");
            outputOption.Aliases.Add("-o");
            indexOption.Aliases.Add("-i");

            command.Add(sourceOption);
            command.Add(outputOption);
            command.Add(downloadHostOption);
            command.Add(indexOption);

            command.SetAction(async parseResult =>
            {
                var source = parseResult.GetValue(sourceOption);
                var output = parseResult.GetValue(outputOption);
                var downloadHost = parseResult.GetValue(downloadHostOption);
                var index = parseResult.GetValue(indexOption);

                await GenerateInstructionsTask.Run(source, output, downloadHost, index);
            });

            return command;
        }

        private static Command CreateBuildIndexCommand()
        {
            var command = new Command("build-index", "Build a protobuf lookup cache from the YAML source set.");
            command.Aliases.Add("build");

            var sourceOption = new Option<string>("--source");
            sourceOption.Description = "YAML source set root.";
            sourceOption.Required = true;
            var outputOption = new Option<string>("--output");
            outputOption.Description = "Protobuf index output file.";
            outputOption.Required = true;

            sourceOption.Aliases.Add("-s");
            outputOption.Aliases.Add("-o");

            command.Add(sourceOption);
            command.Add(outputOption);

            command.SetAction(async parseResult =>
            {
                var source = parseResult.GetValue(sourceOption);
                var outputFile = parseResult.GetValue(outputOption);

                await BuildIndexTask.Run(source, outputFile);
            });

            return command;
        }
    }
}
