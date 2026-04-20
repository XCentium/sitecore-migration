# Nevnet.Sitecore.Restore

`Nevnet.Sitecore.Restore` is the database restore utility split out from the migration tool.

It currently ships as one host:
- `Restore.exe` supports `restore-db`

## Usage

```text
Restore.exe restore-db --db <name> --user <name> --password <pwd> --d <file> --c <connection-string> [--uo]
```

Short aliases:
- `--db` / `-db`
- `--user` / `-u`
- `--password` / `-p`
- `--d` / `-d`
- `--c` / `-c`
- `--uo` / `-uo`

## Requirements

- A SQL connection string with permission to drop and create databases.
- A `.dacpac` or `.bacpac` file path passed to `--d`.
- Optional `--uo` if you want to update an existing contained user password instead of failing.

## Behavior

- Drops the target database if it exists.
- Restores or imports the supplied package.
- Creates or updates the contained database user.
- Grants `db_datareader`, `db_datawriter`, and `EXECUTE` to that user.

## Build and publish

```text
dotnet restore ..\Nevnet.Sitecore.Migration.sln
dotnet build ..\Nevnet.Sitecore.Migration.sln -c Debug
dotnet publish .\Cli\Nevnet.Sitecore.Restore.Cli.csproj -c Release -f net481
dotnet publish .\Cli\Nevnet.Sitecore.Restore.Cli.csproj -c Release -f net8.0
```

The debug executable output is `Cli\bin\Debug\net481\Restore.exe` and `Cli\bin\Debug\net8.0\Restore.dll`.
The release publish outputs are under `Cli\bin\Release\net481\publish\` and `Cli\bin\Release\net8.0\win-x64\publish\`.
The `net8.0` publish is framework-dependent single-file.
