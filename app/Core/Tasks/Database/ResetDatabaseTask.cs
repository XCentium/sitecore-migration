using Microsoft.Extensions.Logging;
using Microsoft.SqlServer.Dac;
using System;
using System.Data.SqlClient;
using System.Threading.Tasks;

namespace Nevnet.Sitecore.Migration.Tasks
{
    public sealed class ResetDatabaseTask
    {
        private readonly ILogger logger;

        public ResetDatabaseTask(ILogger<ResetDatabaseTask> logger)
        {
            this.logger = logger;
        }

        public async Task RunAsync(string dbName, string user, string password, string dacpacPath, string dbConnectionString, bool dbUserOverwrite)
        {
            logger?.LogInformation("Resetting target database...");

            // 1. Drop the database if it exists
            logger?.LogInformation("Dropping database '{DbName}' if it exists.", dbName);
            using (var connection = new SqlConnection(dbConnectionString))
            {
                await connection.OpenAsync().ConfigureAwait(false);
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = $@"
USE [tempdb]
IF EXISTS (SELECT 1 FROM sys.databases WHERE [name] = N'{dbName}')
BEGIN
ALTER DATABASE [{dbName}] SET AUTO_UPDATE_STATISTICS_ASYNC OFF
ALTER DATABASE [{dbName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE
DROP DATABASE [{dbName}]
END";
                    await command.ExecuteNonQueryAsync().ConfigureAwait(false);
                }
            }
            logger?.LogInformation("Dropped database '{DbName}' if it existed.", dbName);

            // 2. Deploy the dacpac
            logger?.LogInformation("Restoring file to '{DbName}'.", dbName);
            var dacServices = new DacServices(dbConnectionString);
            if (dacpacPath.EndsWith(".dacpac"))
                using (var dacpac = DacPackage.Load(dacpacPath))
                    dacServices.Deploy(dacpac, dbName, upgradeExisting: true);
            else
                using (var dacpac = BacPackage.Load(dacpacPath))
                    dacServices.ImportBacpac(dacpac, dbName);

            logger?.LogInformation("Restored '{DbName}' from file.", dbName);

            // 3. Create or update the contained user
            logger?.LogInformation("Creating user '{User}' in '{DbName}'.", user, dbName);
            using (var connection = new SqlConnection(dbConnectionString))
            {
                await connection.OpenAsync().ConfigureAwait(false);

                // 1. Enable contained database authentication if needed
                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = $@"
USE [{dbName}]
IF (SELECT [value] FROM sys.configurations WHERE name = 'contained database authentication') = 0
BEGIN
    EXEC sp_configure 'contained database authentication', 1;
    RECONFIGURE;
END";
                    await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
                }

                // 2. Set containment to partial
                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = $"ALTER DATABASE [{dbName}] SET containment = partial;";
                    await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
                }

                // 3. Wait for containment to be applied
                bool isContained = false;
                for (int i = 0; i < 10; i++)
                {
                    using (var checkCmd = connection.CreateCommand())
                    {
                        checkCmd.CommandText = $"SELECT DATABASEPROPERTYEX('{dbName}', 'containment')";
                        var result = await checkCmd.ExecuteScalarAsync();
                        if (result != DBNull.Value && result != null && int.TryParse(result.ToString(), out int containmentLevel))
                        {
                            if (containmentLevel == 1)
                            {
                                isContained = true;
                                break;
                            }
                        }
                    }
                    await Task.Delay(500).ConfigureAwait(false);
                }
                if (!isContained)
                    throw new Exception("Containment level was not set to partial in time.");

                // 4. Create or update the user
                using (var cmd = connection.CreateCommand())
                {
                    cmd.CommandText = $@"
USE [{dbName}]
IF EXISTS (SELECT 1 FROM sys.database_principals WHERE [name] = N'{user}')
BEGIN
    IF {ToSqlBit(dbUserOverwrite)} = 0
    BEGIN
        THROW 50000, 'User already exists. Pass --uo or --db-user-overwrite to update the password.', 1;
    END

    ALTER USER [{user}] WITH PASSWORD = '{password}';
END
ELSE
BEGIN
    CREATE USER [{user}] WITH PASSWORD = '{password}';
END
IF IS_ROLEMEMBER('db_datareader', '{user}') = 0
    EXEC sp_addrolemember 'db_datareader', [{user}];
IF IS_ROLEMEMBER('db_datawriter', '{user}') = 0
    EXEC sp_addrolemember 'db_datawriter', [{user}];
GRANT EXECUTE TO [{user}];";
                    await cmd.ExecuteNonQueryAsync().ConfigureAwait(false);
                }
            }

            logger?.LogInformation("Created user '{User}' in '{DbName}'.", user, dbName);
        }

        private static int ToSqlBit(bool value)
        {
            return value ? 1 : 0;
        }
    }
}
