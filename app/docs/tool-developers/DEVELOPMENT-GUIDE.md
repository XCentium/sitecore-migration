# Migration Tool Development Guide

This guide is for developers who change Nevnet Sitecore Migration itself. Migration project authors should use the [Project Quickstart](../project-developers/QUICKSTART.md) and [Migration Authoring Reference](../project-developers/AUTHORING-REFERENCE.md).

Read [Architecture](../../ARCHITECTURE.md) before changing public contracts, provider behavior, index persistence, caching, hosting, or instruction publication.

## Repository layout

| Path | Responsibility |
| --- | --- |
| `Sdk` | Plugin and provider contracts, query values, field snapshots and projections, and instruction types. |
| `Core` | Runtime implementation: repositories, query execution, caching, protobuf indexes, hosting, plugin loading, and atomic output. |
| `Yaml` | YAML provider and streaming Sitecore serialization parser. |
| `Cli` | Command composition, job-file loading, JSON output, and exit-code mapping. |
| `Tests/Sdk.Tests` | Public SDK contracts and field behavior. |
| `Tests/Runtime.Tests` | Runtime, query, cache, hosting, instruction, and publication behavior. |
| `Tests/Yaml.Tests` | Parser, hydration, normalization, blob, index, and concurrency behavior. |
| `Tests/Cli.Tests` | Command parsing, discovery, validation, JSON, and exit behavior. |
| `Tests/TestSupport` | Shared test fixtures and helpers. |
| `Tests/Yaml.Benchmarks` | Repeatable parser and corpus benchmarks. |
| `Tests/Baselines` | Golden wire-format output. |
| `Tests/Verification` | Recorded acceptance results. |
| `scripts/Migrate-Data.ps1` | Target-side Sitecore instruction consumer. |
| `scripts/LINQPad.linq` | Embedded-host example. |

## Dependency boundaries

```text
SDK <- Runtime
SDK <- YAML
CLI -> Runtime + YAML
```

These boundaries are enforced by project references and tests:

- migration plugins reference SDK only;
- provider implementations reference SDK only;
- Runtime owns provider-neutral repository and query behavior;
- Runtime does not reference YAML;
- CLI is the composition root that registers Runtime and YAML.

Avoid moving host behavior into SDK or provider-specific behavior into Runtime.

## Build and test

From `app`:

```powershell
dotnet restore .\Nevnet.Sitecore.Migration.sln
dotnet build .\Nevnet.Sitecore.Migration.sln -c Debug
dotnet test .\Nevnet.Sitecore.Migration.sln -c Debug --no-build
```

Run the Release suite before finishing a change:

```powershell
dotnet test .\Nevnet.Sitecore.Migration.sln -c Release -m:1
```

Publish both supported command hosts:

```powershell
dotnet publish .\Cli\Nevnet.Sitecore.Migration.Cli.csproj -c Release -f net481
dotnet publish .\Cli\Nevnet.Sitecore.Migration.Cli.csproj -c Release -f net8.0
```

The outputs are:

- `Cli\bin\Release\net481\publish\Migrate.exe`;
- `Cli\bin\Release\net8.0\publish\Migrate.dll`.

Run `git diff --check` before finishing. Text files use UTF-8 without BOM and CRLF line endings.

The current acceptance scope and last recorded counts are in [Behavior Checklist](../../Tests/Behavior-Checklist.md).

## Design rules

### Keep queries synchronous and provider-neutral

Repositories build one in-memory metadata index. `FindById`, `FindByPath`, and `Query` operate only on that index. Field values and blobs remain deferred asynchronous reads.

Do not add an asynchronous field predicate to `ItemQuery`. A migration author can hydrate inside the loop and use ordinary `continue` logic.

### Keep instruction output separate from querying

Queries select and enumerate items. Instruction sinks serialize actions. Neither should own the other.

The default instruction sink belongs to the host. Additional sinks belong to migration code and must be sealed through asynchronous disposal before the host commits the entry.

### Keep provider concerns inside providers

A provider owns:

- connecting to or opening its data source;
- producing metadata records and opaque locators;
- loading complete immutable field snapshots;
- targeted blob reads;
- concurrent-read safety;
- source-specific parsing and normalization;
- identity, format version, capabilities, and diagnostics.

Runtime owns:

- in-memory query semantics;
- job-level field caching;
- protobuf persistence;
- repository aliases and lifecycle;
- instruction publication;
- fatal provider-fault latching.

### Preserve observable contracts

Changes to these areas require focused tests:

- public SDK type and method signatures;
- path scopes, exclusions, filter placement, result grouping, and duplicates;
- field selection, normalization, source metadata, and publication filtering;
- NDJSON action and property names;
- media sentinel and blob URL format;
- CLI command names, aliases, options, JSON envelopes, and exit codes;
- target PowerShell interpretation;
- persisted index compatibility and validation;
- atomic output publication and failure reporting.

## Adding or changing SDK API

The SDK targets `netstandard2.0`. Keep plugin-facing dependencies minimal.

For a public API change:

1. Define the smallest provider-neutral contract in `Sdk`.
2. Add contract tests in `Tests/Sdk.Tests`.
3. Implement host behavior in Runtime or source behavior in a provider.
4. Add observable integration tests in the owning test project.
5. Update the [Migration Authoring Reference](../project-developers/AUTHORING-REFERENCE.md).
6. Compile a representative SDK-only plugin when the entry contract changes.

Prefer concrete value objects and ordinary control flow. Do not introduce staged action builders that combine selection, hydration, transformation, and instruction output.

## Adding a provider

A provider implements `IRepositoryProvider`. `OpenAsync` returns an `IOpenRepositorySource` with a stable identity and an ordered set of `ProviderIndexRecord` values.

Each record must contain:

- non-empty item and template IDs;
- parent ID when one exists;
- name and canonical path;
- an opaque `ProviderItemLocator` understood by that provider.

The open source must:

- support concurrent `LoadFieldsAsync` and `LoadBlobValueAsync` calls;
- return complete immutable `IItemFields` snapshots;
- honor cancellation;
- expose accurate `RepositoryCapabilities`;
- validate a supplied persisted index against source identity and locator expectations;
- throw `RepositoryFormatException` for malformed source content.

Implement `IProviderDiagnostics` when requests, retries, throttling, timeouts, cancellation, upstream enumeration, or concurrency are meaningful.

Register the provider in a host with `MigrationRuntimeBuilder.AddProvider`. Add CLI configuration only when the shipped CLI should compose it.

## YAML provider work

The YAML provider implements the Sitecore serialization dialect rather than general YAML.

Maintain separate parser paths for:

- header-only index scanning;
- complete field hydration;
- targeted blob reads.

Malformed known structures fail with file and line context. Unknown properties may be ignored for forward tolerance. List-field normalization remains provider-owned because it repairs a Sitecore serialization representation detail.

Any parser change should include focused small fixtures and, when performance or allocation could change materially, a benchmark run against the available full corpus. Do not make `.scindex` an implicit source or fallback.

## Field snapshots and caching

Providers return complete immutable snapshots. Runtime caches by repository and item ID. Projection always creates a detached `FieldContainer`.

Cache behavior must preserve:

- transparent default reads;
- single flight for concurrent misses;
- bypass and refresh options;
- item and repository invalidation;
- optional shared memory limit;
- least-recently-used eviction;
- no retention for oversized snapshots;
- accurate statistics;
- cancellation that does not poison later reads.

Blob payloads stay outside the standard field cache.

Partial field hydration is deferred. Do not introduce field-selection cache keys without a measured use case and a complete interaction design for providers, projection, and eviction.

## Instruction output

`InstructionFile` validates and serializes one instruction per line to a staging file in the destination directory. `InstructionOutputEntry` seals all files and publishes them.

Publication behavior must retain:

- unique normalized names;
- output containment;
- periodic buffered and durable flushes;
- atomic move for new destinations;
- atomic replacement for existing destinations;
- staging cleanup after cancellation or failure;
- reports that identify already committed files if a later file fails.

Never publish a job after a fatal provider-format fault, even if plugin code caught the immediate exception.

## CLI work

The CLI uses `System.CommandLine`. Keep human output on standard error when `--json` is active so standard output remains one parseable document.

Preserve the exit-code categories documented in the authoring reference. Job-file paths resolve relative to the job file, while direct command-line paths resolve from the current directory. Explicit scalar command options override job-file values.

When adding an option:

1. add it to command help;
2. add it to the configuration model and merge rules;
3. validate it before migration code runs;
4. include it in `--check` where applicable;
5. add human and JSON tests;
6. document it for project developers.

## Target PowerShell consumer

The PowerShell script is part of the wire contract. It accepts local, remote, or embedded NDJSON and applies instructions through Sitecore APIs.

Changes require fixture coverage for the affected NDJSON shape and manual validation in a compatible Sitecore context. Preserve the existing action names, field maps, reset and blob sentinels, source language/version metadata, and media download routing unless a coordinated format change is intentional.

## Documentation ownership

Keep audience-specific details in their designated location:

- `docs/project-developers/QUICKSTART.md`: first successful project workflow;
- `docs/project-developers/AUTHORING-REFERENCE.md`: complete migration-author surface;
- `docs/tool-developers/DEVELOPMENT-GUIDE.md`: repository development workflow;
- `ARCHITECTURE.md`: design boundaries and rationale;
- `Tests/Behavior-Checklist.md`: verified acceptance evidence;
- `README.md`: short audience router and product overview.

When behavior changes, update code, tests, and the owning documentation in the same change.
