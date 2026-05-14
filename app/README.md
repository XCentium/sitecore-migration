# Nevnet.Sitecore.Migration

`Nevnet.Sitecore.Migration` is the migration tool for generating and building Sitecore migration data.

It currently ships with a CLI host and a reusable runtime API:
- `Migrate.exe` supports `generate-instructions` and `build-index`.
- `Nevnet.Sitecore.Migration` contains the shared host-facing API and the lower-level execution engine in separate namespaces.

Current shipping state:
- The CLI host builds for `net481` and `net8.0`.
- Plugin authors reference `Nevnet.Sitecore.Migration.Sdk` from the `Sdk` project.
- Host orchestration lives in the `Nevnet.Sitecore.Migration.Hosting` namespace; execution lives in `Nevnet.Sitecore.Migration.Runtime`.

The CLI tool is command-line driven. There is no interactive menu.

## Usage

```text
Migrate.exe generate-instructions --source <root> [--output-folder <folder>] --entry-point <name>[,<name>...] [--index <file>] [--target <root>] [--target-index <file>] [--provider <name>] [--target-provider <name>] [--plugin-assembly <dll>]
Migrate.exe build-index --source <root> [--output <file>] [--provider <name>]
Migrate.exe --help
```

Short aliases by command:
- `generate-instructions`: `--source` / `-s`, `--output-folder` / `-o`, `--index` / `-i`, `--target` / `-t`, `--target-index` / `-ti`, `--provider` / `-p`, `--target-provider` / `-tp`, `--plugin-assembly` / `-a`, `--entry-point` / `-e`
- `build-index`: `--source` / `-s`, `--output` / `-o`, `--provider` / `-p`

The YAML provider has built-in field-normalization defaults. To override them from the CLI, create `Cli/appsettings.json` using `Cli/appsettings.json.example` as a template:

```json
{
  "Providers": {
    "Yaml": {
      "FieldNormalization": {
        "PipeDelimitedFieldTypes": [ "Checklist", "TreelistEx" ],
        "SeededFieldIds": [ "{12C33F3F-86C5-43A5-AEB4-5598CEC45116}" ]
      }
    }
  }
}
```

Direct host usage from LINQPad or another script host:

```csharp
using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Hosting;
using Nevnet.Sitecore.Migration.Runtime;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Source;
using Nevnet.Sitecore.Migration.Yaml;

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());

using var app = MigrationApp.Create(options =>
{
    options.LoggerFactory = loggerFactory;
    options.ConfigureServices = services => services.AddYamlMigrationProvider(new YamlRepositoryOptions
    {
        FieldNormalization = new FieldNormalizationOptions
        {
            PipeDelimitedFieldTypes = new[] { "Checklist", "TreelistEx" },
            SeededFieldIds = new[] { "{12C33F3F-86C5-43A5-AEB4-5598CEC45116}" }
        }
    });
});

await app.GenerateBatchAsync(
    new MigrationBatchOptions
    {
        SourcePath = @"D:\migration\items",
        OutputFolder = @"D:\migration\output"
    },
    new[]
    {
        MigrationBatchEntry.Create("content", builder =>
        {
            builder.Path("/sitecore/content")
                .RootAndDescendants()
                .CreateItem();
        })
    });
```

LINQPad can also bind the same JSON provider settings as the CLI without creating a full Generic Host:

```csharp
using Microsoft.Extensions.Logging;
using Nevnet.Sitecore.Migration.Hosting;

using var loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());

using var app = MigrationApp.CreateFromJson(
    @"D:\migration\appsettings.json",
    loggerFactory);
```

For manual index reuse, drop down to a session from the same app:

```csharp
var session = app.CreateSession(new MigrationSessionOptions
{
    SourcePath = @"D:\migration\items"
});

await session.BuildSourceIndexAsync();

await session.GenerateInstructionsAsync(
    new MigrationGenerationOptions
    {
        OutputPath = @"D:\migration\output\content.ndjson"
    },
    builder =>
    {
        builder.Path("/sitecore/content")
            .RootAndDescendants()
            .CreateItem();
    });
```

If you want to work directly at the runtime/provider level, construct `MigrationRuntime` yourself:

```csharp
var runtimeLogger = loggerFactory.CreateLogger<MigrationRuntime>();
var yamlLogger = loggerFactory.CreateLogger<YamlRepositoryProvider>();

var runtime = new MigrationRuntime(
    runtimeLogger,
    new IRepositoryProvider[]
    {
        new YamlRepositoryProvider(
            yamlLogger,
            new YamlRepositoryOptions
            {
                FieldNormalization = new FieldNormalizationOptions
                {
                    PipeDelimitedFieldTypes = new[] { "Checklist", "TreelistEx" },
                    SeededFieldIds = new[] { "{12C33F3F-86C5-43A5-AEB4-5598CEC45116}" }
                }
            })
    });

var session = runtime.CreateSession(new MigrationSessionOptions
{
    SourcePath = @"D:\migration\items"
});

await session.BuildSourceIndexAsync();

await session.GenerateInstructionsAsync(
    new MigrationGenerationOptions
    {
        OutputPath = @"D:\migration\migrationdata.ndjson"
    },
    builder =>
    {
        builder.Path("/sitecore/content")
            .RootAndDescendants()
            .CreateItem();
    });
```

`BuildSourceIndexAsync()` keeps the index in memory by default. Pass an output path if you also want it written to disk, then reuse the cached repository for multiple generate runs. `GenerateInstructionsAsync()` on a session expects the required repositories to have been loaded first. If you want runtime logging in a host script, reference `Microsoft.Extensions.Logging.Abstractions` and pass an `ILogger` into `MigrationRuntime`. You can use the same logger for runtime and YAML provider, or provide a separate `YamlRepositoryProvider` logger as shown above.

The CLI is a Generic Host app and binds YAML setting overrides from `Cli/appsettings.json` using the options pattern. The canonical section is `Providers:Yaml`. LINQPad and other lightweight hosts can use `MigrationApp.CreateFromJson(...)`, register YAML options through `services.AddYamlMigrationProvider(...)`, or drop down to `YamlRepositoryProvider` construction.

Notes:
- `generate-instructions` and `build-index` both require an explicit `--source` path.
- `generate-instructions` defaults `--output-folder` to the current working directory and requires at least one `--entry-point`. You can repeat `--entry-point` or pass a comma-delimited list in a single argument, including spaces after commas.
- `build-index` defaults `--output` to `source-index.pb` in the current working directory.
- `--provider` defaults to `yaml`. Built-in YAML normalization defaults are used unless `appsettings.json` provides overrides under `Providers:Yaml`.
- `--plugin-assembly` and `--entry-point` let you load a custom generator method from a referenced DLL. `--entry-point` is required. If you omit `--plugin-assembly`, the CLI first checks already-loaded AppDomain assemblies and then scans a local `plugins` folder for attributed entry points. When a plugin lives in its own folder, the host also probes that folder for the plugin's dependent DLLs.
- Framework-only dependencies such as `System.Web` must run under the `net481` CLI host. They are not loadable from the `net8.0` publish.
- `MigrationApp` is the host-friendly entry point. `MigrationGenerationOptions` and `MigrationIndexOptions` remain available for direct runtime/session use.
- `generate-instructions --index` hydrates lookups from a protobuf cache instead of scanning YAML first.
- `When(...)` is a block guard. Actions before the first `When(...)` run for every item, and a later `When(...)` keeps applying until the next `When(...)` or `Path(...)`.
- Built-in fluent actions now have sync-first, field-aware, target-aware, and async overloads. Use `c.SourceItem` for source metadata, `c.TargetItem` for same-ID target metadata when a target repository is configured, and `IItemFields` parameters when you want preloaded read-only field snapshots.
- Repository-backed fields are read-only snapshots. Use `.Project().Latest().NormalizeToLatest().Build()` or a similar projection chain to produce a detached mutable `FieldContainer` for updates.
- `[[Blob]]` is preserved in update payloads and resolved later against the source corpus when the runtime emits instructions.
- Source selection and target routing are separate concerns. `First()`, `Latest()`, and `Published(...)` choose which source versions enter the pipeline; `NormalizeToFirst()`, `NormalizeToLatest()`, `NormalizeToPublished()`, and `NormalizeToVersion(...)` choose which target version gets updated.
- `NormalizeToFirst()` and `NormalizeToLatest()` may create a single initial target version when the target language has no version to update. `NormalizeToPublished()` must find a publish-valid target version, otherwise the target script warns and skips.
- Numeric target routing is explicit. `NormalizeToVersion(...)` supports exact-match-only routing and optional padded-version retention; the target script creates or pads multiple versions only when that mode is selected.
- Versioned field maps can include internal routing metadata. `__SrcLang` and `__SrcVer` preserve the source version for blob lookups after target normalization; `__TargetExactMatchOnly` and `__KeepPaddedVersions` control numeric target routing. The target-side field writer ignores these keys as fields.
- Blob-backed fields are serialized as internal sentinels and reconstructed later by the target-side script. The NDJSON stays host-agnostic; the PowerShell step supplies the source host and source database when it rebuilds the media fetch URL.
- The write side remains NDJSON.
- Item traversal is parent-first for `RootAndDescendants()` and `DescendantsOnly()`, so parent items are emitted before children. Sibling order follows repository order.
- `.module.json` files are ignored.

## Custom generator plugins

The CLI can run migration rules from a separate assembly instead of the built-in fluent block.

Recommended workflow:
- create a class library that references `Nevnet.Sitecore.Migration`
- mark a static method with `[MigrationEntry("your.name")]`
- have the method accept `IMigrationBuilder`, then configure the fluent rules and return `void` or `Task`
- build the DLL and copy any dependent DLLs beside it, then either:
  - pass it with `--plugin-assembly`, or
  - copy it into a `plugins` folder next to `Migrate.exe`

This repository includes [Nevnet.Sitecore.Migration.Tests](Tests/Nevnet.Sitecore.Migration.Tests.csproj) as a sample plugin-style project. It is intended to behave like user-authored migration code.

Discovery order when `--plugin-assembly` is omitted:
1. already-loaded AppDomain assemblies
2. DLLs in `.\plugins`
3. built-in rules if nothing is found

Example plugin invocation:

```text
Migrate.exe generate-instructions --source ..\..\..\items --provider yaml --plugin-assembly .\Tests\bin\Debug\net8.0\Nevnet.Sitecore.Migration.Tests.dll --entry-point tests.sample
Migrate.exe generate-instructions --source ..\..\..\items --output-folder migration-output --provider yaml --plugin-assembly .\Tests\bin\Debug\net8.0\Nevnet.Sitecore.Migration.Tests.dll --entry-point tests.content,tests.layout
```

If you omit `--entry-point`, the CLI will fail. Batch generation always requires at least one entry point. Repeat `--entry-point` or use a comma-delimited list to generate multiple files in one run. Each output file is named from the resolved migration entry name.
Plugin methods can be synchronous or async:
- `void Configure(IMigrationBuilder builder)`
- `Task ConfigureAsync(IMigrationBuilder builder)`

The source repositories are async all the way. The YAML provider targets `netstandard2.0` and uses async file streams for reads and writes instead of the newer `File.*Async` convenience APIs. The runtime keeps repository-backed metadata lookups index-based and synchronous where that is purely in-memory, but field hydration remains async.

## Preparing a source set

Use Sitecore CLI `ser pull` or SPE to export YAML files into a source set folder.

Recommended layout:
- keep the exported folder structure intact if you want path lookups to match the Sitecore tree
- point `--source` at the root of that source set

Example commands:

```text
Migrate.exe generate-instructions --source ..\..\..\items --provider yaml --entry-point tests.sample
Migrate.exe build-index --source ..\..\..\items --provider yaml
Migrate.exe generate-instructions --source ..\..\..\items --output-folder migration-output --index source-index.pb --provider yaml --entry-point tests.sample
Migrate.exe generate-instructions --source ..\..\..\items --output-folder migration-output --provider yaml --plugin-assembly .\MyMigration.dll --entry-point my-custom-step
Migrate.exe generate-instructions --source ..\..\..\items --output-folder migration-output --provider yaml --plugin-assembly .\Tests\bin\Debug\net481\Nevnet.Sitecore.Migration.Tests.dll --entry-point tests.sample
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
- Keep `Nevnet.Sitecore.Migration.Sdk` as the only plugin-facing reference surface.

