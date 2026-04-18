# Nevnet.Sitecore.Migration

`Nevnet.Sitecore.Migration` is a .NET Framework 4.8.1 console tool for Sitecore migration work.

It currently supports three commands:
- `restore-db` drops and restores a target database from the command line.
- `generate-instructions` reads a YAML source set and emits NDJSON instructions.
- `build-index` creates a protobuf lookup cache from the same YAML source set.

Current shipping state:
- The CLI host ships from `Cli\bin\Release\net481\publish\Migrate.exe`.
- `Nevnet.Sitecore.Migration` remains a separate referenceable library for plugin authors.
- .NET 8 / single-file packaging is deferred to a later session so the current net481 tool can ship unchanged.

The tool is command-line driven. There is no interactive menu.

## Usage

```text
Migrate.exe restore-db --db <name> --user <name> --password <pwd> --d <file> --c <connection-string> [--uo]
Migrate.exe generate-instructions --source <root> --output <file> [--download-host <host>] [--index <file>] [--provider <name>] [--plugin-assembly <dll>] [--entry-point <name>]
Migrate.exe build-index --source <root> --output <file> [--provider <name>]
Migrate.exe --help
```

Short aliases by command:
- `restore-db`: `--db` / `-db`, `--user` / `-u`, `--password` / `-p`, `--d` / `-d`, `--c` / `-c`, `--uo` / `-uo`
- `generate-instructions`: `--source` / `-s`, `--output` / `-o`, `--index` / `-i`, `--download-host` / `-d`, `--provider` / `-p`, `--plugin-assembly` / `-a`, `--entry-point` / `-e`
- `build-index`: `--source` / `-s`, `--output` / `-o`, `--provider` / `-p`

Notes:
- `restore-db` expects a full admin SQL connection string with permission to drop and create databases.
- If the contained user already exists, the command fails unless you pass `--uo` or `--db-user-overwrite`, in which case it updates the password in place.
- `generate-instructions` and `build-index` both require an explicit `--source` path.
- `generate-instructions` requires an explicit `--output` path.
- `build-index` requires an explicit `--output` path.
- `--provider` defaults to `yaml`. The CLI resolves a provider-neutral source adapter by name, so the host stays agnostic even as more backends are added.
- `--download-host` sets the default host for media/blob URL projection. A path-specific `WithDownloadHost(...)` can override it inside custom generator code.
- `--plugin-assembly` and `--entry-point` let you load a custom generator method from a referenced DLL. If you omit `--plugin-assembly`, the CLI first checks already-loaded AppDomain assemblies and then scans a local `plugins` folder for attributed entry points. The task still owns `ExecuteAsync()`.
- `generate-instructions --index` hydrates lookups from a protobuf cache instead of scanning YAML first.
- The write side remains NDJSON.
- Item traversal is parent-first for `RootAndDescendants()` and `DescendantsOnly()`, so parent items are emitted before children. Sibling order is not guaranteed.
- `.module.json` files are ignored.

## Custom generator plugins

The CLI can run migration rules from a separate assembly instead of the built-in fluent block.

Recommended workflow:
- create a class library that references `Nevnet.Sitecore.Migration`
- mark a static method with `[MigrationEntry("your.name")]`
- have the method accept and return `InstructionGenerator`, or return `Task<InstructionGenerator>` if it needs async repo work
- build the DLL and either:
  - pass it with `--plugin-assembly`, or
  - copy it into a `plugins` folder next to `Migrate.exe`

This repository includes [Nevnet.Sitecore.Migration.Tests](Tests/Nevnet.Sitecore.Migration.Tests.csproj) as a sample plugin-style project. It is intended to behave like user-authored migration code.

Discovery order when `--plugin-assembly` is omitted:
1. already-loaded AppDomain assemblies
2. DLLs in `.\plugins`
3. built-in rules if nothing is found

Example plugin invocation:

```text
Migrate.exe generate-instructions --source ..\..\..\items --output migrationdata.ndjson --provider yaml --plugin-assembly .\Tests\bin\Debug\net481\Nevnet.Sitecore.Migration.Tests.dll --entry-point tests.sample
```

If you omit `--entry-point`, the CLI will use the only matching attributed method. If it finds more than one, it will ask you to disambiguate with `--entry-point`.
Plugin methods can be synchronous or async:
- `InstructionGenerator Configure(InstructionGenerator generator)`
- `Task<InstructionGenerator> ConfigureAsync(InstructionGenerator generator)`

The source repositories are async all the way. On `net481`, the YAML provider uses async file streams for reads and writes instead of the newer `File.*Async` convenience APIs.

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
Migrate.exe generate-instructions --source ..\..\..\items --output migrationdata.ndjson --provider yaml --plugin-assembly .\MyMigration.dll --entry-point my-custom-step
Migrate.exe generate-instructions --source ..\..\..\items --output migrationdata.ndjson --provider yaml --entry-point my-custom-step
Migrate.exe generate-instructions --source ..\..\..\items --output migrationdata.ndjson --provider yaml --plugin-assembly .\Tests\bin\Debug\net481\Nevnet.Sitecore.Migration.Tests.dll --entry-point tests.sample
```

## Build and publish

```text
dotnet restore .\Nevnet.Sitecore.Migration.sln
dotnet build .\Nevnet.Sitecore.Migration.sln -c Debug
dotnet publish .\Cli\Nevnet.Sitecore.Migration.Cli.csproj -c Release
```

The debug executable output is `Cli\bin\Debug\net481\Migrate.exe`.
The release publish output is `Cli\bin\Release\net481\publish\Migrate.exe`.

## Deferred Work

- Upgrade the CLI host to .NET 8 in a later session.
- Evaluate single-file packaging for the CLI host after the plugin and provider loading model is finalized.
- Keep `Nevnet.Sitecore.Migration` as a separate referenceable library/package for plugin authors.
