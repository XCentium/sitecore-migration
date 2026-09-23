# Architecture

## Purpose

Nevnet Sitecore Migration creates deterministic NDJSON instruction files from indexed content repositories. Migration code uses a small SDK, while hosts compose the runtime with one or more providers.

The framework is designed around these rules:

- Queries use synchronous in-memory metadata.
- Repository opening and field access may perform asynchronous work.
- Query selection and instruction output are independent.
- Field caching is automatic and configurable at the host boundary.
- Providers own data-source parsing and concurrent read safety.
- Instruction files retain the established wire format and are published atomically.

## Assembly boundaries

```text
SDK <- Runtime
SDK <- YAML
CLI -> Runtime + YAML
```

`Nevnet.Sitecore.Migration.Sdk` contains the contracts used by migration plugins and providers. A plugin needs to reference only this assembly.

`Nevnet.Sitecore.Migration.Runtime` owns repository composition, the metadata index, query execution, field caching, persisted indexes, plugin discovery, migration jobs, and instruction output. It does not reference a concrete provider.

`Nevnet.Sitecore.Migration.Yaml` implements the YAML provider and references only the SDK.

`Nevnet.Sitecore.Migration.Cli` is the composition root for command-line execution and targets `net481` and `net8.0`.

## Hosting models

### Attributed plugins

The primary model is a DLL with one or more attributed entry methods:

```csharp
[MigrationEntry("copy.content")]
public static async Task RunAsync(
    IMigrationJob job,
    CancellationToken cancellationToken)
{
    // Migration code
}
```

The host derives the default output name from the attribute, opens all configured repositories, creates the job-scoped field cache, invokes entries in caller order, and publishes each successful entry as `<name>.ndjson`.

The host resolves its SDK assembly as the shared contract assembly. Plugin discovery reports signature and SDK compatibility errors before execution.

### Embedded hosts

LINQPad and custom applications can reference Runtime plus their chosen providers. `MigrationRuntimeBuilder` composes providers, `OpenSessionAsync` opens reusable repositories and caches, and `RunAsync` creates an instruction scope for one migration entry.

Hosts can register their own repository objects with explicit borrowed or owned disposal semantics. They can also construct a job around an existing instruction output entry.

## Repositories and providers

Each configured repository has a unique alias such as `source`, `target`, or `archive`. Migration code retrieves it through `job.Repositories`.

A provider opens an `IOpenRepositorySource` asynchronously. The source exposes:

- metadata records and provider locators for index construction;
- asynchronous complete field snapshots;
- asynchronous targeted blob reads;
- provider identity, format version, corpus identity, and optional diagnostics.

Runtime converts provider records into one provider-neutral in-memory index. Query execution never performs provider I/O.

Providers must support concurrent field and blob reads. The YAML provider bounds concurrent reads and uses independent streams and parser state for each request.

## Index lifecycle

The in-memory index is the authoritative query structure for an open repository. It stores item identity, name, path, parent, template, child relationships, and the provider locator needed for deferred hydration.

Providers can enumerate records directly, or a host can load the same metadata from the product-owned protobuf format. Protobuf loading is explicit and validates schema version, provider identity, provider format version, corpus identity, repository alias, and locator type. Loading never falls back to another index source.

The YAML provider builds indexes by scanning physical `.yml` and `.yaml` headers. It ignores `.scindex` files. A loaded protobuf index trusts its metadata snapshot; locator containment is validated immediately and missing files fail when their items are accessed.

## Query model

`ItemQuery` selects items through one or more ordered path scopes. Each `.Path(...)` scope contains one or more ordered roots and chooses one of five traversal modes:

- root only;
- root and direct children;
- root and all descendants;
- direct children only;
- descendants only.

Each `Path(...)` call immediately creates an explicit path scope containing one or more ordered roots. `ExcludePath(...)` immediately creates a nested exclusion scope. Both default to `RootAndDescendants`; traversal methods replace that default. Scope-local `Where(...)` filters apply to each candidate item, and `WhereAll(...)` filters the combined query result.

Results are grouped by path-scope declaration order and then path argument order. Index order within each path is stable. An item matched by multiple paths appears multiple times by default because each match may represent intentional work. `DistinctItems` removes duplicates, and `ThrowOnDuplicateItems` turns them into an error.

`ExecuteQuery` completes all index-only selection work and returns a materialized, read-only `ItemQueryResult`. Enumerating that result does not execute the query again. Each returned `IItemContext` provides the current item, the selection root, the repository, and asynchronous field and blob access. Field-value filtering belongs inside ordinary control flow after hydration:

```csharp
var results = source.ExecuteQuery(query);

foreach (var current in results)
{
    var fields = await current.GetFieldsAsync(cancellationToken: cancellationToken);
    if (fields.GetValue("Exclude from migration", "en") == "1")
        continue;

    job.Instructions.CreateItemWithFields(current.Item, fields);
}
```

Migration authors control parallelism. Runtime and providers keep concurrent reads safe, while callers choose sequential or parallel loops according to their ordering requirements.

## Field snapshots and projection

`IItemFields` represents one immutable, complete logical field snapshot without blob payload bytes. `FieldContainer` stores shared, unversioned, versioned, and publication metadata behind case-insensitive field lookup.

`Project()` creates a projection builder. It can select languages, explicit versions, first or latest versions, and published versions, then normalize source versions to first, latest, published, or their original keys. `Build()` returns a detached mutable `FieldContainer`; changing it never mutates the cached snapshot.

Projection is deterministic across languages and versions. Published selection uses metadata recorded during hydration, so it remains synchronous and independent of query context.

Setter semantics are uniform:

- a value, including an empty string, writes a field;
- `Reset...` writes the reset sentinel;
- `Remove...` omits a field from the instruction;
- a null setter value makes no mutation.

Instruction serialization preserves source language and source version metadata when normalization changes the target key.

## Field cache

Each open migration session creates a transparent repository field cache. The common path requires no cache code in migration plugins.

The cache key is repository identity plus item identity. It stores immutable complete field snapshots, so projections do not fragment the cache. Concurrent misses for the same key share one provider load.

Hosts can set a memory limit. Bounded mode evicts least recently used snapshots until retained estimated size fits the limit. Oversized snapshots are returned without retention. Diagnostics report hits, misses, shared loads, provider loads, evictions, oversized values, retained bytes, peak bytes, and the configured limit.

`FieldReadOptions.BypassCache` and `FieldReadOptions.RefreshCache` provide per-call control. Sessions can also invalidate one item or clear a repository cache.

Blob payloads use targeted provider reads and are not kept in the ordinary field cache.

## Instructions and publication

Query objects do not own instruction output. `job.Instructions` is a separate host-owned sink available inside or outside query loops.

The sink accepts directly constructed instructions through `Add` and `AddRange`. First-class helpers cover create, create with fields, update fields, rename, move, change template, reset versions, and delete. Indexed items expose equivalent helpers that prepopulate their identity and accept named overrides.

Plugins can create additional sinks with `job.CreateInstructionFile(name)`. The plugin owns and asynchronously disposes these sinks. The default sink remains host-owned.

Each sink writes to a unique staging file in the destination directory. Successful completion flushes and closes the file, then atomically moves or replaces the destination. Failures delete uncommitted staging files. A multi-file job reports any files committed before a later publication failure.

Instruction names reject rooted paths, separators, traversal, and collisions after normalization.

## YAML provider

The YAML parser implements the documented Sitecore serialization subset emitted by `ser pull`. It is a streaming parser with separate header, field, and targeted blob paths.

Supported input includes `.yml` and `.yaml`, UTF-8 with or without a BOM, Windows and Unix line endings, plain scalars, matching single or double outer quotes, and literal `|` blocks used for field and blob values. Folded blocks and chomping indicators are rejected with file and line context.

Known records are validated strictly. Invalid identifiers, versions, indentation, duplicate known keys, incomplete records, and malformed field structures fail execution. Unknown properties are ignored so later serializer metadata can coexist with the supported dialect.

Sitecore list field normalization belongs to the provider because serialized list values may lose their delimiter. The provider recognizes field definitions that require list normalization and restores the logical pipe-delimited value during hydration.

Field-format failures latch the repository as fatal. Instruction publication is blocked even if migration code catches the immediate provider exception.

## Media behavior

Media instructions retain the established sentinel and routing metadata. Ordinary hydration keeps blob placeholders, while `GetBlobValueAsync` loads a requested payload. The target PowerShell consumer and NDJSON property names form part of the wire contract.

## CLI

The command surface is:

```text
migrate generate
migrate entries
migrate index build
migrate index inspect
```

Command aliases support existing automation. `generate` accepts direct options or a versioned job file. Job files can declare any number of named repositories and provider-specific options. Explicit command options override scalar job-file values.

`generate --check` resolves the plugin, validates requested entries and output names, opens repositories, and builds or loads indexes without invoking migration code or publishing instructions.

`--json` emits one versioned document on standard output. Diagnostics and progress use standard error. Exit codes distinguish usage, plugin discovery, repository or index, migration or provider content, publication, and cancellation failures.

## Error and cancellation rules

Configuration and provider-format errors fail fast with actionable context. Cancellation flows through repository opening, index work, field reads, plugin execution, output flushing, and publication. Temporary remote-provider failures may use bounded retries and timeouts configured by the host; malformed provider content is never retried.

## Verification

The solution contains separate SDK, Runtime, YAML, CLI, shared support, and benchmark projects. Tests cover public contracts, query order and duplicate policies, cache behavior, concurrent provider access, field projection and normalization, exact NDJSON values, parser failures, atomic publication, CLI behavior, and protobuf reuse on both target frameworks.

Review-only MGIC migrations were compiled against the SDK alone during acceptance. Their generated instruction payloads match a checked-in golden baseline, and scan-built and protobuf-loaded executions are byte-identical. The review sources remain outside this repository. Recorded reports are kept under `Tests/Verification/Mgic`.

`Tests/Behavior-Checklist.md` records the current acceptance evidence.

## Deferred work

Field selection and partial hydration remain deferred. Complete immutable snapshots keep the provider contract, cache key, projection model, and migration code simpler. A provider can optimize its own initial load without exposing partial snapshots to plugin authors.
