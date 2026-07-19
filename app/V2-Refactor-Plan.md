# V2 Migration Tool Refactor Plan

## Summary
Refactor the migration tool so the source of truth is a file-backed repository of serialized Sitecore items, with SCS-style YAML as the first supported format. The write side stays NDJSON-based. The console host is command-driven, and the commented fluent block in `GenerateInstructionsTask` remains the parity reference.

## Status

### Done
- Split the solution into `Sdk`, `Runtime`, `Yaml`, and `Cli` project folders.
- Added the public plugin SDK in `Sdk` and moved the runtime builder/serializer into `Runtime`.
- Added `IItemRepository`, `IItem`, and the YAML-backed repository/index.
- Moved the host-agnostic task handlers into `Runtime` so they can be reused by non-CLI hosts later.
- Switched the fluent builder from `Sitecore.Data.SourceItems.SourceItem` to `IItem` and `IMigrationBuilder`.
- Preserved the current fluent scope concepts:
  - `Path(...)`
  - `RootOnly()`
  - `ChildrenOnly()`
  - `DescendantsOnly()`
  - `RootAndDescendants()`
  - `When(...)` as a block guard
  - `Then(...)`
- Replaced the implicit normalize default with explicit target-routing methods:
  - `NormalizeToFirst()`
  - `NormalizeToLatest()`
  - `NormalizeToPublished()`
  - `NormalizeToVersion(int, bool exactMatchOnly = false, bool keepPaddedVersions = false)`
- Documented target routing semantics: First/Latest may create only an initial target version, Published requires an existing publish-valid target version, and numeric routing is the only mode that pads multiple versions.
- Removed `ExecuteAsync()` from the plugin contract.
- Kept `FieldContainer` as the instruction payload shape.
- Added helper methods for source-backed field access.
- Added blob sentinels so the runtime can reconstruct media URLs later without baking source-host details into the NDJSON.
- Added a protobuf-based persisted lookup cache and a `build-index` command.
- Scoped the field cache to the active `.Path()` execution.
- Trimmed the parser's biggest allocation hotspots by switching to streaming reads and cheaper string handling.
- Kept traversal parent-first so parents are emitted before children during descendant walks.
- Removed obsolete Sitecore-era config, App_Data, lib, GraphQL, and legacy task dependencies from the active build.
- Converted the solution/project to an SDK-style, NuGet.org-based workflow.
- Renamed the executable to `Migrate.exe`.
- Updated the README and agent guidance to the current command-line and source-set terminology.
- Moved the active source code into `Runtime`, `Yaml`, and `Cli` project folders.
- Set the active build to `AnyCPU` with `Prefer32Bit = false`.
- Moved the DacFx/SQL path into a separate host and task library so the source-driven CLI can stay lean.
- Added `--provider` / `-p` to the source-driven commands, defaulting to `yaml`.
- Added a plugin entry-point hook for custom generator assemblies, including async plugin setup support.
- Added `app/Tests` as a sample plugin-style assembly for attributed migration entry points.
- Converted the active source contract to async all the way so future remote providers can share the same shape; the YAML provider now uses async file-stream reads and writes on `netstandard2.0`.
- Multi-targeted the CLI and sample plugin projects for `net481;net8.0`.
- Replaced the YAML-specific source factory with a provider-neutral `IRepositoryProvider` seam so the CLI can stay provider-agnostic.
- Added source-driven target corpus support by item ID, with target metadata exposed as `c.TargetItem` through sync index lookup.
- Split repository-backed fields from mutable update payloads: `IItemFields` / `ItemFieldSnapshot` are read-only field snapshots, and `FieldContainer` remains the mutable instruction payload.
- Added sync and async fluent delegate overloads that can request preloaded source fields and target fields by parameter shape.
- Kept blob sentinels in the runtime instruction payload so `[[Blob]]` survives update generation and is resolved against the source corpus later.
- Split the large test surface into focused runtime, projection, YAML corpus, and failure-path test files.
- Added a public runtime host API so LINQPad or another C# host can call `GenerateInstructionsAsync(...)` and `BuildIndexAsync(...)` directly.

### Partial
- YAML parsing covers the current source-set shape, including shared fields, language-level unversioned fields, and versioned fields.
- The generator runs end to end against the current source set, but the parity rule block is still commented out.
- `When(...)` now behaves as a block guard: actions before the first `When(...)` apply to all items, and a later `When(...)` remains active until the next `When(...)` or `Path(...)`.
- Numeric target routing is explicit and supports exact-match-only mode plus optional padded-version cleanup. Internal map keys (`__SrcLang`, `__SrcVer`, `__TargetExactMatchOnly`, `__KeepPaddedVersions`) are part of the NDJSON routing metadata and are ignored by field writes.
- Blob-backed fields remain host-agnostic in NDJSON; the target-side script reconstructs the fetch URL from the serialized relative path plus runtime source host/database settings.
- The protobuf cache stores lookup state only; it does not replace the YAML files for lazy field hydration.
- Field names currently come from YAML `Hint` values when present, with a fallback in code for malformed files.
- The custom generator hook uses an attributed method in an external assembly and configures `IMigrationBuilder`; the runtime owns execution. If no plugin assembly is specified, the CLI checks already-loaded AppDomain assemblies first and then scans a local `plugins` folder for attributed entry points.
- `app/Tests` is a sample plugin-style assembly you can use to exercise the extension path without coupling the CLI to the implementation.
- The YAML provider targets `netstandard2.0` and keeps async file I/O on that path.

### Deferred
- Template metadata support is not part of the critical path unless a real rule needs it.
- `.module.json` files are ignored.
- `.item`, ItemService, or other adapters can be added later if needed.
- Relative path support for target-side parent resolution can be added later if a concrete workflow needs it; document the exact meaning of `.` before introducing it.
- Broader field-type helpers should be added only as concrete rules require them.
- Cache validation fingerprints can wait until the source set or startup cost justifies them.
- Validate `net8.0` single-file publish and trimming on the source-driven CLI after plugin loading is fully pinned down.
- Consider a later framework/package split only if plugin authors need a narrower SDK surface than `Sdk`.

### Still To Do
- Exercise the repository against a larger updated YAML source set.
- Add broader field-type helpers as concrete rules require them.
- Tighten the command-line parsing ergonomics only if the V2 workflow starts to feel too manual.
- Keep the repo structure aligned with the split-host layout if more hosts or providers are added.
- Keep the plugin discovery path aligned with the sample `app/Tests` assembly and the `plugins` folder workflow if more extension points are added.

## Candidate Next Features

- Add host-agnostic presentation helpers for `__Renderings` and `__Final Renderings`. Treat layout XML as a typed field value: parse with `XDocument`, expose rendering occurrences for filtering/moving/updating, and serialize back to Sitecore layout XML without adding `Sitecore.Kernel` to the source-driven runtime.
- Keep V1 target corpus behavior source-driven. Existing `Path(...)` selection enumerates source items only; do not add target-driven path selection until there is a concrete target-only workflow such as delete/report target extras.
- Keep `c.TargetItem` as metadata-only context state resolved through sync index lookup. Do not add `c.TargetFields`; target field access should come from target-field-aware delegate overloads.
- In docs and samples, name field-aware lambda parameters by role, for example `(c, sourceFields)` and `(c, sourceFields, targetFields)`, since both field parameters share the `IItemFields` type.
- Use field-aware delegate overloads for source or target field access. Sparse `UpdateFields(c => new FieldContainer()...)` rules should not load fields; `UpdateFields((c, fields) => ...)` preloads source fields asynchronously before invoking the sync delegate.
- Keep repository-backed item fields read-only. Projection flows should use `fields.Project().Latest().NormalizeToLatest().Build()` to create a detached mutable `FieldContainer`.
- Provider implementations must keep `GetById(Guid)`, `GetChildren(Guid)`, `IItem.Parent`, `IItem.Children`, and `c.TargetItem` as index-backed metadata lookups only. Field parsing and YAML/file reads belong behind async field/blob APIs.
- Keep async escape hatches on fluent actions where user-owned async work is realistic, including `WhenAsync`, all built-in instruction actions, and `ThenAsync`.
- Keep `FieldContainer` mutable for detached update payloads and sentinel values such as `[[Blob]]` and `[[Reset]]`.

## Test Cases
- Index a YAML source set and resolve items by ID and path.
- Enumerate root, children, and descendants scopes, with parent-first traversal for descendants.
- Parse shared, unversioned, and versioned field blocks from YAML.
- Run a small fluent slice against the YAML repository and verify the emitted instruction shape.
- Run the command-line host with valid commands, invalid commands, and help flags.
- Verify sparse `UpdateFields(c => new FieldContainer()...)` rules do not load source or target fields.
- Verify `IItemFields` snapshots are read-only and `Project().Build()` returns a detached mutable `FieldContainer`.
- Verify `c.TargetItem` returns same-ID target metadata when available, returns null when no target corpus or target item exists, and target-field-aware overloads pass null target fields when no target item exists.
- Verify blob sentinels survive instruction generation and resolve to media URLs only when the runtime has source item context.
- Verify YAML repository failure paths such as missing source roots, missing indexes, malformed field definitions, and unversioned blob fields.
- Verify `Path(...)` remains source-driven when a target corpus is configured.
- Verify missing same-ID target items can be used in predicates without exceptions.
- Verify each built-in action supports context-based, source-field-aware, source-and-target-field-aware, and async delegate overloads without requiring plugin authors to use `.Then(...)` for ordinary dynamic values.

## Assumptions
- YAML is the only first-release source adapter.
- The source set is the full pulled serialization set.
- Field names come from `Hint` when present.
- The commented fluent block in `GenerateInstructionsTask` is the reference for future parity work, but the active execution path is now async end to end.
- The source-driven commands will default to `yaml` until another provider is implemented.
- The future .NET 8 migration should preserve the split between the source-driven single-file CLI host, the separate restore host, and the referenceable core assembly/package.
- The next-session framework decision should balance broad consumer compatibility against the host deployment simplification that comes from a modern .NET CLI.




