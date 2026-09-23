# Migration Authoring Reference

This reference documents the complete supported surface for developers who write and run migration projects. Start with the [Quickstart](QUICKSTART.md) if you have not generated an instruction file yet.

## Contents

- [Plugin contract](#plugin-contract)
- [Repositories](#repositories)
- [Queries](#queries)
- [Item contexts and fields](#item-contexts-and-fields)
- [Field projection](#field-projection)
- [FieldContainer](#fieldcontainer)
- [Instructions](#instructions)
- [Media and blobs](#media-and-blobs)
- [Caching and parallel execution](#caching-and-parallel-execution)
- [Additional instruction files](#additional-instruction-files)
- [CLI reference](#cli-reference)
- [Job files and multiple repositories](#job-files-and-multiple-repositories)
- [Persisted indexes](#persisted-indexes)
- [Target PowerShell options](#target-powershell-options)
- [Embedded hosting](#embedded-hosting)
- [YAML provider behavior](#yaml-provider-behavior)
- [Errors, cancellation, and output safety](#errors-cancellation-and-output-safety)

## Plugin contract

A plugin references `Nevnet.Sitecore.Migration.Sdk.dll` and exposes one or more public static methods marked with `MigrationEntryAttribute`:

```csharp
[MigrationEntry("CopyContent", Description = "Copy content to the new site")]
public static async Task RunAsync(
    IMigrationJob job,
    CancellationToken cancellationToken)
{
    // Migration code
}
```

The supported parameters are exactly `IMigrationJob` and `CancellationToken`, and the return type is `Task`. Attribute names must be unique among the selected entries. The name determines the default `<name>.ndjson` output file after filename normalization.

The job exposes:

| Member | Purpose |
| --- | --- |
| `job.Repositories` | Access all named repositories opened by the host. |
| `job.Instructions` | Add instructions to the entry's default output file. |
| `job.CreateInstructionFile(name)` | Create an additional caller-owned instruction file. |

The host owns the default instruction sink. Plugin code must asynchronously dispose every additional sink it creates.

## Repositories

Every repository has a case-insensitive alias. Simple CLI runs create `source`; `--target` adds `target`. A job file can add any number of repositories.

```csharp
var source = job.Repositories.Get("source");
var target = job.Repositories.Get("target");
var archive = job.Repositories.GetOrDefault("archive");
```

`Get` throws when the alias is missing. `GetOrDefault` returns `null`.

`IItemRepository` exposes:

| Member | Behavior |
| --- | --- |
| `Alias` | Repository alias. |
| `Identity` | Provider name, corpus identity, and provider format version. |
| `ItemCount` | Number of indexed items. |
| `FindById(Guid)` | Find indexed metadata by ID, or return `null`. |
| `FindByPath(string)` | Find indexed metadata by path, or return `null`. |
| `ExecuteQuery(ItemQuery)` | Execute an index query immediately and return its read-only result. |
| `GetFieldsAsync(Guid, ...)` | Hydrate fields without a query context. |
| `GetBlobValueAsync(Guid, ...)` | Read one blob value without a query context. |

Opening a repository may be asynchronous. Once open, metadata lookup and query execution are synchronous because they use the in-memory index.

## Queries

### Path scopes

Each `.Path(...)` call immediately creates a path scope and accepts one or more paths. Its default traversal is `RootAndDescendants`. Every path in the scope uses the same traversal and local filters:

| Traversal override | Includes |
| --- | --- |
| `RootOnly()` | The selected root only. |
| `ChildrenOnly()` | Direct children, excluding the root. |
| `DescendantsOnly()` | All descendants, excluding the root. |
| `RootAndChildren()` | The root and direct children. |
| `RootAndDescendants()` | The complete subtree. |

```csharp
var query = ItemQuery.Create()
    .Path(
        "/sitecore/content/Example/Home",
        "/sitecore/content/Example/Global")
    .Build();
```

Results are ordered by path scope, then by the argument order within `.Path(...)`, then in stable parent-first order. Another `.Path(...)` starts a separate scope with its own traversal and filters:

```csharp
var query = ItemQuery.Create()
    .Path(
        "/sitecore/templates/Project/Example",
        "/sitecore/layout/Renderings/Project/Example")
        .RootAndDescendants()
    .Path("/sitecore/content/Example")
        .RootAndDescendants()
    .Build();
```

### Path exclusions

`ExcludePath(...)` immediately creates an exclusion scope inside the current path scope. It accepts one or more paths and defaults to `RootAndDescendants`. The traversal methods override that default:

```csharp
var query = ItemQuery.Create()
    .Path("/sitecore/content/Example/Home")
        .ExcludePath(
            "/sitecore/content/Example/Home/Archive",
            "/sitecore/content/Example/Home/Retired")
            .Where(item => item.TemplateId == retiredPageTemplateId)
        .ExcludePath("/sitecore/content/Example/Home/System")
            .ChildrenOnly()
    .Build();
```

An exclusion path must equal or descend from at least one root in its containing path scope. With overlapping path roots, it applies independently to every root that contains it. An exclusion `.Where(...)` filters individual items in the exclusion traversal set. Nonmatching descendants remain in the query result.

Omitting a traversal method therefore selects or excludes the complete subtree. This is also the default for directly constructed `ItemPathScope` and `ItemExclusionScope` objects.

After configuring an exclusion, call `.EndExclusion()` when another `.Where(...)` must apply to its containing path scope. Starting another `.ExcludePath(...)` or `.Path(...)`, applying a query-wide option, or calling `.Build()` does not require it.

### Metadata filters

Queries can filter fields already stored in the index: item ID, template ID, name, path, and arbitrary synchronous predicates over `IndexedItem`.

`Where` on a path scope applies to every path declared by that `.Path(...)` call:

```csharp
.Where(item => item.Name != "Archive")
```

`Where` on an exclusion scope controls which items are subtracted. `WhereAll` applies after every path scope is combined:

```csharp
.WhereAll(item => item.TemplateId != standardValuesTemplateId)
```

Structured filters support serialization and avoid embedding executable predicates:

```csharp
.Where(new ItemMetadataFilter
{
    IncludeTemplateIds = new[] { articleTemplateId, landingPageTemplateId },
    ExcludeItemIds = ignoredIds,
    NameEquals = "Home"
})
```

Available `ItemMetadataFilter` properties are `IncludeItemIds`, `ExcludeItemIds`, `IncludeTemplateIds`, `ExcludeTemplateIds`, `NameEquals`, and `PathEquals`. Convenience constructors include `TemplateIn(...)` and `ItemNotIn(...)`.

The query is detached from a repository and can be reused. `ExecuteQuery` resolves roots, applies scopes, exclusions, metadata filters, duplicate handling, and ordering immediately. It returns an `ItemQueryResult`, which is a materialized `IReadOnlyList<IItemContext>` associated with the query and repository.

```csharp
var sourceResults = source.ExecuteQuery(query);
var targetResults = target.ExecuteQuery(query);
```

Query validation and execution errors are raised by `ExecuteQuery`, before either result is enumerated. Field-value filters require hydration and therefore belong inside the loop:

```csharp
var results = source.ExecuteQuery(query);

foreach (var current in results)
{
    var fields = await current.GetFieldsAsync(
        cancellationToken: cancellationToken);

    if (fields.GetValue("Exclude from migration", "en") == "1")
        continue;

    // Emit instructions.
}
```

### Duplicate handling

An item selected by multiple paths or path scopes appears once per match by default. This preserves intentional repeated work.

```csharp
.DistinctItems()             // Keep the first match.
.ThrowOnDuplicateItems()    // Fail when a later selection matches it again.
```

### Direct scope objects

For programmatic construction and ID-based roots, use `ItemPathScope` and `ItemExclusionScope`:

```csharp
var scope = new ItemPathScope
{
    Roots = new[] { ItemRoot.FromId(contentItemId) },
    Scope = ItemScope.RootAndDescendants,
    Exclusions = new[]
    {
        new ItemExclusionScope
        {
            Roots = new[] { ItemRoot.FromPath(archivePath) },
            Scope = ItemScope.RootAndDescendants
        }
    }
};

var query = ItemQuery.From(scope)
    .Build();
var results = source.ExecuteQuery(query);

foreach (var current in results)
{
    // ...
}
```

`ItemRoot.FromPath(path)` and `ItemRoot.FromId(id)` create explicit roots. `ItemQuery.From(scopes...)` starts a builder from existing scope objects. `WithTraversal(ItemTraversal.ParentFirst)` sets the query traversal policy; parent-first is the supported traversal mode.

### Query JSON

`ItemQueryJson.Serialize(query)` and `ItemQueryJson.Deserialize(json)` allow structured queries to be stored as JSON. Queries containing delegate predicates cannot be serialized; use `ItemMetadataFilter` when the query must cross a process or configuration boundary.

## Item contexts and fields

Each query result is an `IItemContext`:

| Member | Meaning |
| --- | --- |
| `Item` | Current `IndexedItem`. |
| `RootItem` | Actual root that produced the current match. |
| `Repository` | Repository that produced the result. |
| `ScopeIndex` | Zero-based index of the matching `.Path(...)` scope. |
| `PathIndex` | Zero-based path index within that scope. |
| `Sequence` | Stable sequence within the query result. |
| `GetFieldsAsync(...)` | Load the immutable field snapshot. |
| `GetBlobValueAsync(...)` | Load a blob for an optional language and version. |

`IndexedItem` contains `RepositoryAlias`, `Id`, `ParentId`, `TemplateId`, `Name`, and `Path`.

`IItemFields` exposes read-only dictionaries for `Shared`, `Unversioned`, `Versioned`, and `PublishedVersions`. Field-name and language lookup is case-insensitive.

Use the narrowest convenient reader:

```csharp
var title = fields.GetLatestVersion("en", "Title");
var displayName = fields.GetUnversioned("en", "__Display name");
var workflow = fields.GetShared("__Workflow");
var exact = fields.GetVersioned("fr-CA", 3, "Title", defaultValue: "Untitled");
```

`TryGetShared`, `TryGetUnversioned`, and `TryGetVersioned` avoid defaults. `ForLanguage` returns unversioned fields for one language. `ForVersion` returns one version map. The indexer and `GetValue` search shared first, then the requested language/version, then unversioned and latest version according to the supplied arguments.

Snapshots are immutable and safe to share between concurrent readers. `ToFieldContainer()` returns a detached mutable copy of all fields. Advanced code can use `ItemFieldSnapshot.Empty` or `ItemFieldSnapshot.FromContainer(container, publishedVersions)` to construct immutable snapshots.

## Field projection

Projection selects and transforms a detached subset before it is written to an instruction.

### Select languages and versions

```csharp
var fieldsForEnglish = fields.Project()
    .ForLanguages("en")
    .ForVersions(1, 2)
    .Build();
```

Selectors include:

- `ForLanguage(language, versions...)`;
- `ForLanguages(languages...)`;
- `ForVersion(version)` and `ForVersions(versions...)`;
- `ForFirstVersion()` for every language or selected languages;
- `WithShared()` and `WithoutShared()`.

`Latest()`, `First()`, and `Published()` select exactly one source version per included language. Languages without a qualifying published version are omitted by `Published()`.

### Normalize target versions

After selecting one version per language, choose the target version key:

```csharp
var latestAsFirst = fields.Project()
    .Latest()
    .NormalizeToFirst()
    .Build();

var firstAsLatest = fields.Project()
    .First()
    .NormalizeToLatest()
    .Build();

var published = fields.Project()
    .Published()
    .NormalizeToPublished()
    .Build();
```

`NormalizeToVersion(number, exactMatchOnly, keepPaddedVersions)` targets a numbered Sitecore version. `exactMatchOnly` skips the update when that target version does not already exist. Otherwise, the target can create intermediate versions to reach the requested number. Those padding versions are removed after the instruction unless `keepPaddedVersions` is true. Normalization records `__SrcLang` and `__SrcVer` so the target script knows which source version produced a normalized value.

Normalization requires exactly one selected version per language. Call `Latest()`, `First()`, `Published()`, or otherwise reduce the selection before normalizing.

### Transform during projection

Projection transforms include:

- `RenameField` and `RenameFields`;
- `MapField` for all or one language/version;
- `ResetField` for all or one language/version;
- `SetShared`, `SetUnversioned`, and `SetVersioned`;
- `SetFirstVersion`, `SetLatestVersion`, and `SetPublishedVersion`;
- `Compute(Action<FieldContainer>)` for multi-field changes.

```csharp
var projected = fields.Project()
    .Latest()
    .NormalizeToLatest()
    .RenameField("Old Heading", "Heading")
    .MapField("Title", value => value?.Trim())
    .SetShared("__Workflow", workflowId)
    .Compute(result => result.ResetRenderings())
    .Build();
```

## FieldContainer

`FieldContainer` is the mutable field payload used by `UpdateFieldsInstruction`.

### Set and ensure

- `SetShared`;
- `SetUnversioned` for one language or all existing languages;
- `SetVersioned` for one version or all existing language/version maps;
- `SetFirstVersion`, `SetLatestVersion`, and `SetPublishedVersion`;
- `EnsureLanguage`, `EnsureVersion`, and `EnsureFirstVersion`;
- `Compute` for a block of mutations.

A null setter value makes no mutation. An empty string is a real value and is serialized.

### Reset and remove

`ResetShared`, `ResetUnversioned`, `ResetVersioned`, `ResetFirstVersion`, `ResetLatestVersion`, and `ResetPublishedVersion` write the `[[Reset]]` sentinel. The target interprets this as a field reset.

`RemoveShared`, `RemoveUnversioned`, `RemoveVersioned`, `RemoveFirstVersion`, `RemoveLatestVersion`, and `RemovePublishedVersion` omit a field from the instruction. `ResetRenderings()` resets shared `__Renderings` and versioned `__Final Renderings` entries.

`Prune()` removes empty dictionaries. `Clear()` empties the container. `Clone()` creates a detached copy. `IsEmpty` reports whether any fields remain.

`FirstVersionKey`, `LatestVersionKey`, and `PublishedVersionKey` expose the symbolic target keys when direct dictionary access is required. `ResetValue` and `BlobSentinel` expose the wire sentinels.

### Read values

`FieldContainer` offers the same `TryGet...`, `Get...`, `GetLatestVersion`, and `GetValue` convenience methods as an immutable field snapshot.

The public `Shared`, `Unversioned`, and `Versioned` dictionaries remain available when direct manipulation is more practical.

## Instructions

The supported instructions are:

| Type | Effect |
| --- | --- |
| `CreateItemInstruction` | Create an item with ID, name, parent, and template. |
| `UpdateFieldsInstruction` | Apply a `FieldContainer`. |
| `RenameItemInstruction` | Rename an item. |
| `MoveItemInstruction` | Move an item to another parent. |
| `ChangeTemplateInstruction` | Change its template. |
| `ResetVersionsInstruction` | Remove the target item's existing language versions. |
| `DeleteItemInstruction` | Delete an item. |

### Sink helpers

The common helpers add an instruction immediately:

```csharp
job.Instructions.CreateItem(item);
job.Instructions.UpdateFields(item, projectedFields);
job.Instructions.RenameItem(item, "New name");
job.Instructions.MoveItem(item, parentId);
job.Instructions.ChangeTemplate(item, newTemplateId);
job.Instructions.ResetVersions(item);
job.Instructions.DeleteItem(item);
```

Every helper also has an ID-based form for work performed outside a query:

```csharp
job.Instructions.CreateItem(itemId, name, parentId, templateId);
job.Instructions.UpdateFields(itemId, fields);
job.Instructions.DeleteItem(itemId);
```

`CreateItemWithFields` emits a create instruction followed by an update when fields are present. It accepts explicit values, an `IndexedItem`, or an existing `CreateItemInstruction`.

### Item helpers

An `IndexedItem` can create instruction objects without writing them:

```csharp
var create = current.Item.CreateItem(parentId: replacementParentId);
var update = current.Item.UpdateFields(projectedFields);
var move = current.Item.MoveItem(replacementParentId);

job.Instructions.AddRange(new IInstruction[] { create, update, move });
```

Item helpers cover every instruction type and prepopulate the item ID. `CreateItem` also prepopulates name, parent ID, and template ID. Named overrides replace only the supplied values.

### Direct construction

`Add` and `AddRange` accept directly constructed instruction objects:

```csharp
job.Instructions.Add(new CreateItemInstruction
{
    ItemId = itemId,
    Name = "Settings",
    Parent = parentId,
    TemplateId = templateId
});
```

This is useful when all target information is known without querying a repository.

## Media and blobs

Ordinary field hydration does not retain blob payload bytes. Blob fields use `FieldContainer.BlobSentinel` (`[[Blob]]`).

`ResolveBlobSentinelsAsync(context)` returns a cloned container in which blob sentinels are replaced with target-consumable media URLs containing the media ID and MD5. It uses source language/version metadata when a projection normalized version keys.

You can also call `current.GetBlobValueAsync(language, version, cancellationToken)` or `repository.GetBlobValueAsync(itemId, ...)` directly. The returned provider value is base64 data. Blob payloads are not retained in the normal field cache.

The YAML provider also restores pipe delimiters for supported Sitecore list field types whose serialized values use line breaks.

## Caching and parallel execution

Field caching is enabled automatically and is unbounded for the session unless a memory cap is configured. The cache stores complete immutable snapshots by repository and item ID. Concurrent cache misses for one item share a single provider load.

Most plugins should use the default call:

```csharp
var fields = await current.GetFieldsAsync(
    cancellationToken: cancellationToken);
```

Per-read overrides are available:

```csharp
var uncached = await current.GetFieldsAsync(
    FieldReadOptions.BypassCache,
    cancellationToken);

var refreshed = await current.GetFieldsAsync(
    FieldReadOptions.RefreshCache,
    cancellationToken);
```

`FieldReadOptions.Default` is equivalent to omitting the options argument. Bypass reads do not read or populate the cache. Refresh reads contact the provider and replace the retained snapshot.

The CLI option `--field-cache-memory-mb` enables a shared approximate memory cap. Bounded caches use least-recently-used eviction. Values larger than the cap are returned without retention.

Repositories and the YAML provider support concurrent field and blob reads. Migration code may use a parallel loop when instruction order is unimportant. The instruction sink is safe for concurrent additions, but concurrent timing determines instruction order. Use a sequential loop whenever ordering carries meaning.

## Additional instruction files

The default file name comes from the migration entry. Create separate outputs when a migration must partition work:

```csharp
await using var media = job.CreateInstructionFile("CopyMedia");
media.Add(new DeleteItemInstruction { ItemId = obsoleteMediaId });
```

Asynchronous disposal seals the additional sink. The host publishes it with the default sink after the entry returns successfully. Names cannot contain rooted paths, directory separators, traversal segments, or collide after normalization.

If any sink or the entry fails, uncommitted staging files are removed. A multi-file operation can report files that were already committed before a later publication failure.

## CLI reference

### Generate

```text
Migrate generate [options]
```

| Option | Purpose |
| --- | --- |
| `-s`, `--source` | Source repository path. |
| `-a`, `--assembly` | Plugin DLL. |
| `-e`, `--entry` | Entry name. Repeat it or supply comma-separated names. |
| `-o`, `--output` | Output directory; defaults to the current directory. |
| `-p`, `--provider` | Source provider; defaults to `yaml`. |
| `-i`, `--index` | Load a persisted source index. |
| `-t`, `--target` | Add a repository with alias `target`. |
| `-ti`, `--target-index` | Load the target repository's persisted index. |
| `-tp`, `--target-provider` | Target provider; defaults to the source provider. |
| `--field-cache-memory-mb` | Approximate shared field-cache limit. |
| `--job` | Load a versioned JSON job file. |
| `--check` | Validate without invoking migration code or publishing files. |
| `--json` | Emit one versioned machine-readable result. |

Aliases include `generate-instructions`, `--plugin-assembly`, `--entry-point`, and `--output-folder`.

Selected entries execute in caller order and share one open session.

### Discover entries

```powershell
Migrate entries -a .\Migration.Project.dll
Migrate entries -a .\Migration.Project.dll --json
```

The result includes the attribute name, description, declaring type, method, signature validity, SDK compatibility, and any diagnostic.

### Build and inspect indexes

```powershell
Migrate index build -s .\items -o .\indexes\source.pb
Migrate index inspect -i .\indexes\source.pb
```

`build` and `build-index` are root-level aliases for `index build`. Add `--json` for automation.

### JSON output and exit codes

`--json` writes exactly one schema-versioned JSON document to standard output. Diagnostics and progress use standard error.

| Code | Meaning |
| --- | --- |
| `0` | Success. |
| `2` | Usage or job validation failure. |
| `3` | Plugin discovery, signature, or SDK compatibility failure. |
| `4` | Repository or index failure. |
| `5` | Migration code or fatal provider-content failure. |
| `6` | Instruction publication failure. |
| `130` | Cancellation. |

## Job files and multiple repositories

A job file is the most convenient way to configure several corpuses:

```json
{
  "schemaVersion": 1,
  "assembly": "bin/Example.Migration.dll",
  "entries": [ "CopyTemplates", "CopyContent" ],
  "output": "output",
  "fieldCacheMemoryMb": 512,
  "providerConcurrency": {
    "yaml": 4
  },
  "repositories": [
    {
      "alias": "source",
      "provider": "yaml",
      "source": "items/source",
      "index": "indexes/source.pb",
      "options": {
        "maxConcurrentReads": "4"
      }
    },
    {
      "alias": "target",
      "provider": "yaml",
      "source": "items/target"
    },
    {
      "alias": "archive",
      "provider": "yaml",
      "source": "items/archive",
      "indexOutput": "indexes/archive.pb"
    }
  ]
}
```

Paths inside a job file resolve relative to that file. Explicit command-line scalar options override job-file values. A job must contain a `source` repository alias; every alias must be unique.

`index` loads a protobuf snapshot. `indexOutput` saves the provider metadata after opening. `options` passes string settings to the named provider. The YAML provider currently recognizes `maxConcurrentReads` as a positive integer.

## Persisted indexes

The in-memory index is always used for queries. By default, the YAML provider creates it by scanning physical YAML headers. For repeat runs, build a protobuf index once and load it later:

```powershell
Migrate index build `
  -s "D:\Projects\Example\items" `
  -o "D:\Projects\Example\indexes\source.pb"

Migrate generate `
  -s "D:\Projects\Example\items" `
  -i "D:\Projects\Example\indexes\source.pb" `
  -a ".\Migration.Project.dll" `
  -e CopyContent `
  -o ".\output"
```

Loading is explicit. Runtime validates the index schema, provider identity, format version, corpus identity, alias, and locator types. It does not silently rebuild an incompatible index or compare it with `.scindex`.

The protobuf file represents the corpus metadata at build time. Rebuild it after the serialized corpus changes.

## Target PowerShell options

`Migrate-Data.ps1` accepts:

| Parameter | Purpose |
| --- | --- |
| `-Url` | Download NDJSON from an HTTP/HTTPS URL. |
| `-Path` | Read NDJSON from a local path visible to the target process. |
| `-DryRun` | Preview actions without applying them. |
| `-Database` | Target Sitecore database; defaults to `master`. |
| `-SourceDownloadHost` | Base URL used to retrieve source media blobs. |
| `-SourceDatabase` | Source database supplied during blob retrieval. |
| `-ForceBlobUpdate` | Replace a target blob even when its current MD5 matches. |
| `-SilentEdits` | Control Sitecore silent item editing; defaults to true. |
| `-VerboseOutput` | Control verbose progress output; defaults to true. |

If neither `-Url` nor `-Path` is supplied, the script can read NDJSON pasted into its `EMBEDDED_JSON` block.

The target supports create, update fields, rename, move, change template, reset versions, and delete instructions. Run with `-DryRun` first for every new instruction file.

For shared `__Renderings` or versioned `__Final Renderings`, a value beginning with `[[XDT]]` is interpreted as an XML Document Transform and applied to the existing layout XML. The target environment must be able to load `Microsoft.Web.XmlTransform`. Other fields treat that prefix as an ordinary string.

## Embedded hosting

LINQPad and custom applications can reference Runtime and the providers they need:

```csharp
using Nevnet.Sitecore.Migration.Runtime;
using Nevnet.Sitecore.Migration.Runtime.V3.Caching;
using Nevnet.Sitecore.Migration.Yaml;
using Nevnet.Sitecore.Migration.Yaml.V3;

using var runtime = new MigrationRuntimeBuilder()
    .AddProvider(new YamlRepositoryProvider())
    .Build();

var report = await runtime.RunAsync(
    new MigrationJobOptions
    {
        MigrationName = "CopyContent",
        OutputFolder = outputFolder,
        Repositories = new[]
        {
            RepositoryDefinition.Source("yaml", sourcePath),
            RepositoryDefinition.Target("yaml", targetPath)
        },
        FieldCache = new FieldCacheOptions
        {
            MemoryLimitBytes = 512L * 1024 * 1024
        }
    },
    CopyContent.RunAsync,
    cancellationToken);
```

Open a `MigrationSession` with `MigrationRuntime.OpenSessionAsync` when several jobs should reuse repositories and field caches. `MigrationSession.GetProviderDiagnostics` returns provider counters. `ClearFieldCache(alias)` clears a repository, and `ClearFieldCache(alias, itemId)` invalidates one item.

`MigrationRuntime.CreateJobAsync` returns a caller-owned job and session for manual lifecycle control. `MigrationSession.CreateJob` creates a job on an already open session, while `MigrationSession.RunAsync` owns completion and abort behavior around a delegate. A manually controlled `MigrationJob` exposes `CompleteAsync`, `AbortAsync`, and asynchronous disposal. These lifecycle methods belong to host code; attributed plugin methods continue to let the CLI complete their job. `FieldCacheOptions.Disabled` turns caching off; `RepositoryFieldCaches` can override cache behavior by repository alias.

`RepositoryRegistration.Borrow(repository)` keeps disposal with the caller. `RepositoryRegistration.Own(repository)` transfers disposal to the session. `RepositoryDefinition.Create(alias, provider, source)` creates any named provider-backed repository.

Cache statistics report hits, misses, shared loads, provider loads, evictions, oversized values, retained bytes, peak retained bytes, and the configured limit. Provider diagnostics can report requests, retries, throttling, timeouts, cancellation, upstream enumeration, active requests, and peak concurrency. The CLI includes these values in generation JSON when available.

Advanced hosts can use `RepositoryIndexStore.SaveAsync`, `LoadAsync`, and `InspectAsync` for protobuf lifecycle; `RuntimeItemRepository` to wrap an already opened source; and `InstructionOutputEntry` for custom output ownership. A manually owned output exposes `SealAndPublishAsync`, `AbortAsync`, and asynchronous disposal. `InstructionOutputName.GetFileName` returns the validated normalized filename without creating an output.

Embedded YAML hosts can configure concurrency and field normalization:

```csharp
var provider = new YamlRepositoryProvider(new YamlProviderOptions
{
    MaxConcurrentReads = 4,
    Repository = new YamlRepositoryOptions
    {
        FieldNormalization = new FieldNormalizationOptions
        {
            PipeDelimitedFieldTypes = customListTypes,
            SeededFieldIds = customListFieldIds
        }
    }
});
```

Defaults cover common Sitecore checklist, multilist, tag list, treelist, and tree field types plus the built-in seeded field IDs. Supplying either collection replaces its corresponding default set.

## YAML provider behavior

The provider supports the Sitecore serialization dialect emitted by `ser pull`. It recursively reads `.yml` and `.yaml`, accepts UTF-8 with or without a BOM and Windows or Unix line endings, and parses the scalar and literal-block forms used by Sitecore serialization.

It intentionally ignores `.scindex`. Header scans read index metadata only; complete fields are loaded on demand. Invalid known structure, identifiers, versions, indentation, duplicate keys, and unsupported block forms fail with file and line context. Unknown properties are ignored.

The provider is safe for concurrent reads. Its default maximum is bounded from one to eight according to processor count. Configure it with `providerConcurrency.yaml`, repository option `maxConcurrentReads`, or `YamlProviderOptions.MaxConcurrentReads` in an embedded host.

## Errors, cancellation, and output safety

Cancellation flows through repository opening, index work, field reads, plugin execution, output flush, and publication. Pass the entry's `CancellationToken` to every asynchronous SDK call.

Malformed provider content is fatal for the job. Catching the immediate hydration exception inside plugin code does not allow partial instruction files to publish.

Instruction files are written to staging files in the destination directory. A completed sink is flushed, closed, and atomically moved or replaced at its final path. Failed entries remove uncommitted staging files.

The default output is completed by the host after the entry returns. Plugin code does not call a completion method and does not dispose `job.Instructions`.
