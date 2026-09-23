# Nevnet Sitecore Migration

Nevnet Sitecore Migration generates deterministic NDJSON instruction files from indexed content repositories. Migration plugins select indexed items, load fields when needed, transform those fields, and emit instructions that a target-side PowerShell script applies through Sitecore APIs.

## Choose your documentation

### I am building a migration project

Start here when you need to move Sitecore content for an application:

1. [Migration Project Quickstart](docs/project-developers/QUICKSTART.md) covers `ser pull`, a first C# plugin, the published executable, NDJSON delivery, Cloudflare Quick Tunnels, dry runs, and target execution.
2. [Migration Authoring Reference](docs/project-developers/AUTHORING-REFERENCE.md) documents the complete query, field, projection, instruction, cache, repository, CLI, job-file, index, media, PowerShell, and embedded-host surface.

Migration project plugins reference only `Nevnet.Sitecore.Migration.Sdk.dll`.

### I am changing the migration tool

Use these documents when working in this repository:

1. [Migration Tool Development Guide](docs/tool-developers/DEVELOPMENT-GUIDE.md) covers repository layout, build and test commands, component ownership, provider work, CLI changes, publication behavior, and documentation responsibilities.
2. [Architecture](ARCHITECTURE.md) defines the design boundaries and runtime behavior.
3. [Behavior Checklist](Tests/Behavior-Checklist.md) records the acceptance scope and current verification evidence.
4. [Repository Guidelines](AGENTS.md) contains working conventions for contributors and coding agents.

## Runtime model

```text
SDK <- Runtime
SDK <- YAML
CLI -> Runtime + YAML
```

- `Sdk` contains plugin and provider contracts, queries, fields, and instruction types.
- `Core` builds `Nevnet.Sitecore.Migration.Runtime` with query execution, caching, protobuf indexes, hosting, plugin discovery, and atomic output.
- `Yaml` implements the Sitecore serialization provider.
- `Cli` composes Runtime and YAML into `Migrate.exe` and `Migrate.dll`.

The YAML provider recursively scans physical `.yml` and `.yaml` files. It ignores `.scindex`. A provider-neutral protobuf index can be built and reused when repeated startup cost matters.

## Primary CLI commands

```text
migrate generate -s <source> -a <plugin.dll> -e <entry>[,<entry>...] -o <folder>
migrate entries -a <plugin.dll>
migrate index build -s <source> -o <index.pb>
migrate index inspect -i <index.pb>
```

Run `migrate <command> --help` for the installed executable's exact options.

## Build and test

From `app`:

```powershell
dotnet restore .\Nevnet.Sitecore.Migration.sln
dotnet build .\Nevnet.Sitecore.Migration.sln -c Debug
dotnet test .\Nevnet.Sitecore.Migration.sln -c Release -m:1
dotnet publish .\Cli\Nevnet.Sitecore.Migration.Cli.csproj -c Release -f net481
dotnet publish .\Cli\Nevnet.Sitecore.Migration.Cli.csproj -c Release -f net8.0
```

Detailed contributor instructions are in the [Migration Tool Development Guide](docs/tool-developers/DEVELOPMENT-GUIDE.md).
