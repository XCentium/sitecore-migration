# V2 Migration Tool Refactor Plan

## Summary
Refactor the migration tool so the source of truth is a file-backed repository of serialized Sitecore items, with SCS-style YAML as the first supported format. The write side stays NDJSON-based. The console host is command-driven, and the commented fluent block in `GenerateInstructionsTask` remains the parity reference.

## Status

### Done
- Split the solution into `Core`, `Yaml`, and `Cli` project folders.
- Added `ISourceRepository`, `SourceItem`, and the YAML-backed repository/index.
- Moved the host-agnostic task handlers into `Core` so they can be reused by non-CLI hosts later.
- Switched the fluent builder from `Sitecore.Data.Items.Item` to `SourceItem`.
- Preserved the current fluent scope concepts:
  - `Path(...)`
  - `RootOnly()`
  - `ChildrenOnly()`
  - `DescendantsOnly()`
  - `RootAndDescendants()`
  - `When(...)`
  - `Then(...)`
  - `Execute()`
- Kept `FieldContainer` as the instruction payload shape.
- Added helper methods for source-backed field access.
- Added a protobuf-based persisted lookup cache and a `build-index` command.
- Scoped the field cache to the active `.Path()` execution.
- Trimmed the parser's biggest allocation hotspots by switching to streaming reads and cheaper string handling.
- Kept traversal parent-first so parents are emitted before children during descendant walks.
- Removed obsolete Sitecore-era config, App_Data, lib, GraphQL, and legacy task dependencies from the active build.
- Converted the solution/project to an SDK-style, NuGet.org-based workflow.
- Renamed the executable to `Migrate.exe`.
- Updated the README and agent guidance to the current command-line and source-set terminology.
- Moved the active source code into `Core`, `Yaml`, and `Cli` project folders.
- Set the active build to `AnyCPU` with `Prefer32Bit = false`.
- Swapped DacFx to the current `Microsoft.SqlServer.DacFx` package line.
- Added `--provider` / `-p` to the source-driven commands, defaulting to `yaml`.
- Added path-scoped download-host overrides plus a plugin entry-point hook for custom generator assemblies, including async plugin setup support.
- Added `app/Tests` as a sample plugin-style assembly for attributed migration entry points.
- Converted the active source contract to async all the way so future remote providers can share the same shape; the YAML provider now uses async file-stream reads and writes on `net481`.
- Replaced the YAML-specific source factory with a provider-neutral `ISourceRepositoryProvider` seam so the CLI can stay provider-agnostic.

### Partial
- YAML parsing covers the current source-set shape, including shared fields, language-level unversioned fields, and versioned fields.
- The generator runs end to end against the current source set, but the parity rule block is still commented out.
- The protobuf cache stores lookup state only; it does not replace the YAML files for lazy field hydration.
- Field names currently come from YAML `Hint` values when present, with a fallback in code for malformed files.
- `--download-host` is the default media/blob URL host for the current path scope. `WithDownloadHost(...)` can override it inside custom generator code.
- The custom generator hook uses an attributed method in an external assembly and returns a configured `InstructionGenerator` or `Task<InstructionGenerator>`; the task still executes it with `ExecuteAsync()`. If no plugin assembly is specified, the CLI checks already-loaded AppDomain assemblies first and then scans a local `plugins` folder for attributed entry points.
- `app/Tests` is a sample plugin-style assembly you can use to exercise the extension path without coupling the CLI to the implementation.
- The YAML provider keeps async file I/O on `net481` by using async file streams instead of the newer `File.*Async` helpers.

### Deferred
- Template metadata support is not part of the critical path unless a real rule needs it.
- `.module.json` files are ignored.
- `.item`, ItemService, or other adapters can be added later if needed.
- Broader field-type helpers should be added only as concrete rules require them.
- Cache validation fingerprints can wait until the source set or startup cost justifies them.
- Upgrade the CLI host to .NET 8 once the current contract settles.
- Publish the CLI as a single-file deployable while keeping `Nevnet.Sitecore.Migration` as a separate referenceable library/package for plugin authors.
- Evaluate trimming only after the dynamic plugin and source-provider loading model is fully pinned down.
- Consider a framework split for the next major iteration:
  - `Nevnet.Sitecore.Migration` as `netstandard2.0` for external plugin authors and broader reuse.
  - A `net8.0` CLI host for single-file publish and future deployment simplification.
  - Optionally keep a `net481` host during transition if you need legacy compatibility.
- Confirm the plugin target framework guidance in the next session so user-authored plugins can target `netstandard2.0` when they need maximum compatibility with the current host.

### Still To Do
- Activate a small real parity slice in `GenerateInstructionsTask` and verify NDJSON shape against the old behavior.
- Exercise the repository against a larger updated YAML source set.
- Add broader field-type helpers as concrete rules require them.
- Tighten the command-line parsing ergonomics only if the V2 workflow starts to feel too manual.
- Keep the repo structure aligned with the three-project layout if more hosts or providers are added.
- Keep the plugin discovery path aligned with the sample `app/Tests` assembly and the `plugins` folder workflow if more extension points are added.

## Test Cases
- Index a YAML source set and resolve items by ID and path.
- Enumerate root, children, and descendants scopes, with parent-first traversal for descendants.
- Parse shared, unversioned, and versioned field blocks from YAML.
- Run a small fluent slice against the YAML repository and verify the emitted instruction shape.
- Run the command-line host with valid commands, invalid commands, and help flags.

## Assumptions
- YAML is the only first-release source adapter.
- The source set is the full pulled serialization set.
- Field names come from `Hint` when present.
- The commented fluent block in `GenerateInstructionsTask` is the reference for future parity work, but the active execution path is now async end to end.
- The source-driven commands will default to `yaml` until another provider is implemented.
- The future .NET 8 migration should preserve the split between the single-file CLI host and the referenceable core assembly/package.
- The next-session framework decision should balance broad consumer compatibility against the host deployment simplification that comes from a modern .NET CLI.


