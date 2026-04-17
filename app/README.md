# Nevnet.Sitecore.Migration

`Nevnet.Sitecore.Migration` is a .NET Framework 4.8.1 console tool for Sitecore migration work.

It currently supports three commands:
- `restore-db` drops and restores a target database from the command line.
- `generate-instructions` reads a YAML source set and emits NDJSON instructions.
- `build-index` creates a protobuf lookup cache from the same YAML source set.

The tool is command-line driven. There is no interactive menu.

## Usage

```text
Migrate.exe restore-db --db <name> --user <name> --password <pwd> --d <file> --c <connection-string> [--uo]
Migrate.exe generate-instructions --source <root> --output <file> [--download-host <host>] [--index <file>] [--provider <name>]
Migrate.exe build-index --source <root> --output <file> [--provider <name>]
Migrate.exe --help
```

Short aliases by command:
- `restore-db`: `--db` / `-db`, `--user` / `-u`, `--password` / `-p`, `--d` / `-d`, `--c` / `-c`, `--uo` / `-uo`
- `generate-instructions`: `--source` / `-s`, `--output` / `-o`, `--index` / `-i`, `--download-host` / `-d`, `--provider` / `-p`
- `build-index`: `--source` / `-s`, `--output` / `-o`, `--provider` / `-p`

Notes:
- `restore-db` expects a full admin SQL connection string with permission to drop and create databases.
- If the contained user already exists, the command fails unless you pass `--uo` or `--db-user-overwrite`, in which case it updates the password in place.
- `generate-instructions` and `build-index` both require an explicit `--source` path.
- `generate-instructions` requires an explicit `--output` path.
- `build-index` requires an explicit `--output` path.
- `--provider` defaults to `yaml`. Provider-specific options may be required later if you add another source adapter.
- `generate-instructions --index` hydrates lookups from a protobuf cache instead of scanning YAML first.
- The write side remains NDJSON.
- Item traversal is parent-first for `RootAndDescendants()` and `DescendantsOnly()`, so parent items are emitted before children. Sibling order is not guaranteed.
- `.module.json` files are ignored.

## Preparing a source set

Use Sitecore CLI `ser pull` or SPE to export YAML files into a source set folder.

Recommended layout:
- keep the exported folder structure intact if you want path lookups to match the Sitecore tree
- point `--source` at the root of that source set

Example commands:

```text
Migrate.exe restore-db --db mgic_web_legacy --user webuser --password SIF-Default12345 --d D:\Projects\MGIC\DB\mgic-web-db-2026-4-14.bacpac --c "Data Source=.;User ID=sa;Password=xxx;TrustServerCertificate=True" --uo
Migrate.exe generate-instructions --source ..\..\..\items --output migrationdata.ndjson --provider yaml
Migrate.exe build-index --source ..\..\..\items --output source-index.pb --provider yaml
Migrate.exe generate-instructions --source ..\..\..\items --output migrationdata.ndjson --index source-index.pb --provider yaml
```

## Build

```text
dotnet restore .\Nevnet.Sitecore.Migration.sln
dotnet build .\Nevnet.Sitecore.Migration.sln -c Debug
```

The executable output is `Cli\bin\Debug\net481\Migrate.exe`.
