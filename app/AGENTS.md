# Repository Guidelines

## Architecture

`ARCHITECTURE.md` records the supported design. The implemented dependency graph is:

```text
SDK <- Runtime
SDK <- YAML
CLI -> Runtime + YAML
```

- `Sdk` contains the complete plugin and provider contract. A migration plugin references this assembly only.
- `Core` builds the `Nevnet.Sitecore.Migration.Runtime` assembly. It contains repository/query execution, field caching, protobuf persistence, instruction output, job construction, and plugin discovery. Runtime must not reference a concrete provider.
- `Yaml` is the YAML provider and references only SDK. It recursively scans `.yml` and `.yaml` files and ignores `.scindex`.
- `Cli` is the composition root and targets `net481;net8.0`.
- `Tests` is split into SDK, Runtime, YAML, CLI, shared support, benchmark, golden baseline, and verification areas.

The supported programming model is `IMigrationJob`, `ItemQuery`, and ordinary control flow. Do not introduce action-builder APIs such as `IMigrationBuilder` or `IPathContext`, alternate repository contracts, or Runtime-to-YAML project references.

## Build and test

- `dotnet restore .\Nevnet.Sitecore.Migration.sln`
- `dotnet build .\Nevnet.Sitecore.Migration.sln -c Debug`
- `dotnet test .\Nevnet.Sitecore.Migration.sln -c Debug --no-build`
- `dotnet publish .\Cli\Nevnet.Sitecore.Migration.Cli.csproj -c Release -f net481`
- `dotnet publish .\Cli\Nevnet.Sitecore.Migration.Cli.csproj -c Release -f net8.0`

The CLI commands are:

- `generate` (`generate-instructions` alias)
- `entries`
- `index build`
- `index inspect`
- root-level `build` and `build-index` aliases

The primary plugin invocation is:

```text
migrate generate -s <source> -a <assembly> -e <entries> -o <output>
```

## Contract rules

- Metadata lookup and queries are synchronous over Runtime's in-memory index.
- Repository opening is asynchronous.
- Field and blob reads return `ValueTask` and providers must support concurrent reads.
- Providers expose records and locators through `IOpenRepositorySource`; Runtime owns query, cache, and repository behavior.
- Queries support all five traversal modes, immediate path and exclusion scopes that default to root plus descendants, scope-local filtered exclusions, query-wide `WhereAll`, stable scope/path order, and explicit duplicate handling.
- Ordinary field reads use the transparent job cache. Bypass and refresh are explicit per-read options.
- Hydrated fields are immutable. Projection creates a detached mutable `FieldContainer`.
- The default instruction sink is host-owned. Additional sinks are plugin-owned and must be asynchronously disposed.
- NDJSON publication stages files in the destination directory and commits them atomically per file.
- Invalid provider content is fatal to the job even if plugin code catches the immediate exception.
- Preserve the current NDJSON wire names, media sentinel, target routing metadata, and PowerShell consumer behavior.

## Coding style

Use four-space indentation, braces on separate lines, `PascalCase` for public members, and `camelCase` for locals. Prefer `var` when the inferred type is clear. Keep using directives sorted.

Text files use UTF-8 without BOM and CRLF line endings. Run `git diff --check` before finishing.

## Testing

Protect observable contracts rather than implementation structure. Run the affected project during development and the complete solution on both target frameworks at integration gates.

`Tests\Behavior-Checklist.md` is the acceptance scope. Its entries are requirements, not evidence that the current tree has passed them; report verification only from an actual test or integration run.

Reference inputs under `D:\Projects\MGIC\Migration` and `D:\Projects\FMB\Migration` are read-only. Full-corpus runs write only to a newly created directory under `%TEMP%\Nevnet.Sitecore.Migration\reference-runs`. Never use an existing production NDJSON directory as a test output.

## Read first

- `README.md`
- `docs\tool-developers\DEVELOPMENT-GUIDE.md`
- `ARCHITECTURE.md`
