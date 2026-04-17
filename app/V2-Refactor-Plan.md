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

### Partial
- YAML parsing covers the current source-set shape, including shared fields, language-level unversioned fields, and versioned fields.
- The generator runs end to end against the current source set, but the parity rule block is still commented out.
- The protobuf cache stores lookup state only; it does not replace the YAML files for lazy field hydration.
- Field names currently come from YAML `Hint` values when present, with a fallback in code for malformed files.

### Deferred
- Template metadata support is not part of the critical path unless a real rule needs it.
- `.module.json` files are ignored.
- `.item`, ItemService, or other adapters can be added later if needed.
- Broader field-type helpers should be added only as concrete rules require them.
- Cache validation fingerprints can wait until the source set or startup cost justifies them.

### Still To Do
- Activate a small real parity slice in `GenerateInstructionsTask` and verify NDJSON shape against the old behavior.
- Exercise the repository against a larger updated YAML source set.
- Add broader field-type helpers as concrete rules require them.
- Tighten the command-line parsing ergonomics only if the V2 workflow starts to feel too manual.
- Keep the repo structure aligned with the three-project layout if more hosts or providers are added.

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
- The commented fluent block in `GenerateInstructionsTask` is the reference for future parity work.
- The source-driven commands will default to `yaml` until another provider is implemented.


