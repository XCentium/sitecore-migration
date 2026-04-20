using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Restore.Tasks;
using System;
using System.CommandLine;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Restore.Cli
{
    internal class Program
    {
        static async Task<int> Main(string[] args)
        {
            args ??= Array.Empty<string>();

            var services = new ServiceCollection();
            services.AddLogging(builder => builder.AddConsole());
            services.AddTransient<ResetDatabaseTask>();
            services.AddSingleton(CreateRootCommand);

            using var provider = services.BuildServiceProvider();
            var root = provider.GetRequiredService<RootCommand>();
            var parseResult = root.Parse(args.Length == 0 ? new[] { "--help" } : args);

            return await parseResult.InvokeAsync();
        }

        private static RootCommand CreateRootCommand(IServiceProvider services)
        {
            var root = new RootCommand("Sitecore restore utility.")
            {
                CreateRestoreDatabaseCommand(services)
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
    }
}
