# Nevnet.Sitecore.Migration

`Nevnet.Sitecore.Migration` is the migration tool for generating and building Sitecore migration data.

It currently ships as a single migration host:
- `Migrate.exe` supports `generate-instructions` and `build-index`.

Current shipping state:
- The CLI host builds for `net481` and `net8.0`.
- Plugin authors reference `Nevnet.Sitecore.Migration` from the `Abstractions` project.
- The runtime implementation lives in `Nevnet.Sitecore.Migration.Runtime` and is bundled into the CLI publish output.

The tool is command-line driven. There is no interactive menu.

## Usage

```text
Migrate.exe generate-instructions --source <root> --output <file> --entry-point <name> [--download-host <host>] [--index <file>] [--provider <name>] [--plugin-assembly <dll>]
Migrate.exe build-index --source <root> --output <file> [--provider <name>]
Migrate.exe --help
```

Short aliases by command:
- `generate-instructions`: `--source` / `-s`, `--output` / `-o`, `--index` / `-i`, `--download-host` / `-d`, `--provider` / `-p`, `--plugin-assembly` / `-a`, `--entry-point` / `-e`
- `build-index`: `--source` / `-s`, `--output` / `-o`, `--provider` / `-p`

Notes:
- `generate-instructions` and `build-index` both require an explicit `--source` path.
- `generate-instructions` requires an explicit `--output` path.
- `build-index` requires an explicit `--output` path.
- `--provider` defaults to `yaml`. The CLI resolves a provider-neutral source adapter by name, so the host stays agnostic even as more backends are added.
- `--download-host` sets the default host for media/blob URL projection. A path-specific `WithDownloadHost(...)` can override it inside custom generator code.
- `--plugin-assembly` and `--entry-point` let you load a custom generator method from a referenced DLL. `--entry-point` is required. If you omit `--plugin-assembly`, the CLI first checks already-loaded AppDomain assemblies and then scans a local `plugins` folder for attributed entry points. Plugin methods configure `IMigrationBuilder`; the runtime owns execution.
- `generate-instructions --index` hydrates lookups from a protobuf cache instead of scanning YAML first.
- `When(...)` is a block guard. Actions before the first `When(...)` run for every item, and a later `When(...)` keeps applying until the next `When(...)` or `Path(...)`.
- The write side remains NDJSON.
- Item traversal is parent-first for `RootAndDescendants()` and `DescendantsOnly()`, so parent items are emitted before children. Sibling order is not guaranteed.
- `.module.json` files are ignored.

## Custom generator plugins

The CLI can run migration rules from a separate assembly instead of the built-in fluent block.

Recommended workflow:
- create a class library that references `Nevnet.Sitecore.Migration`
- mark a static method with `[MigrationEntry("your.name")]`
- have the method accept `IMigrationBuilder`, then configure the fluent rules and return `void` or `Task`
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
Migrate.exe generate-instructions --source ..\..\..\items --output migrationdata.ndjson --provider yaml --plugin-assembly .\Tests\bin\Debug\net8.0\Nevnet.Sitecore.Migration.Tests.dll --entry-point tests.sample
```

If you omit `--entry-point`, the CLI will use the only matching attributed method. If it finds more than one, it will ask you to disambiguate with `--entry-point`.
Plugin methods can be synchronous or async:
- `void Configure(IMigrationBuilder builder)`
- `Task ConfigureAsync(IMigrationBuilder builder)`

The source repositories are async all the way. The YAML provider targets `netstandard2.0` and uses async file streams for reads and writes instead of the newer `File.*Async` convenience APIs.

## Preparing a source set

Use Sitecore CLI `ser pull` or SPE to export YAML files into a source set folder.

Recommended layout:
- keep the exported folder structure intact if you want path lookups to match the Sitecore tree
- point `--source` at the root of that source set

Example commands:

```text
Migrate.exe generate-instructions --source ..\..\..\items --output migrationdata.ndjson --provider yaml
Migrate.exe build-index --source ..\..\..\items --output source-index.pb --provider yaml
Migrate.exe generate-instructions --source ..\..\..\items --output migrationdata.ndjson --index source-index.pb --provider yaml
Migrate.exe generate-instructions --source ..\..\..\items --output migrationdata.ndjson --provider yaml --plugin-assembly .\MyMigration.dll --entry-point my-custom-step
Migrate.exe generate-instructions --source ..\..\..\items --output migrationdata.ndjson --provider yaml --plugin-assembly .\Tests\bin\Debug\net481\Nevnet.Sitecore.Migration.Tests.dll --entry-point tests.sample
```

## Build and publish

```text
dotnet restore ..\Nevnet.Sitecore.Migration.sln
dotnet build ..\Nevnet.Sitecore.Migration.sln -c Debug
dotnet publish .\Cli\Nevnet.Sitecore.Migration.Cli.csproj -c Release -f net481
dotnet publish .\Cli\Nevnet.Sitecore.Migration.Cli.csproj -c Release -f net8.0
```

The debug executable output is `Cli\bin\Debug\net481\Migrate.exe` and `Cli\bin\Debug\net8.0\Migrate.dll`.
The release publish outputs are under `Cli\bin\Release\net481\publish\` and `Cli\bin\Release\net8.0\win-x64\publish\`.
Publish the CLI project once per target framework. The shared libraries restore and build automatically as dependencies.
Visual Studio publish profiles are checked in under `Cli\Properties\PublishProfiles\`:
- `Release-net481`
- `Release-net8.0` uses `PublishSingleFile=true` and `SelfContained=false` for a framework-dependent single-file publish

## Deferred Work

- Validate `net8.0` single-file publish and trimming only after plugin loading has stabilized.
- Keep `Nevnet.Sitecore.Migration` as the only plugin-facing reference surface.
