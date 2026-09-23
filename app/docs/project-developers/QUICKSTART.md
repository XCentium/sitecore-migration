# Migration Project Quickstart

This guide is for developers who need to generate and apply Sitecore migration instructions with a published copy of Nevnet Sitecore Migration.

The workflow is:

1. Pull the source Sitecore items to YAML.
2. Create a small C# migration plugin.
3. Compile the plugin against the SDK assembly.
4. Run the published migration executable to generate NDJSON.
5. Make the NDJSON reachable by the target Sitecore instance.
6. Run the target PowerShell script in dry-run mode, review the result, and then apply it.

For every query, field, instruction, cache, repository, and hosting option, see the [Migration Authoring Reference](AUTHORING-REFERENCE.md).

## Prerequisites

You need:

- a working Sitecore CLI project with serialization modules configured for the source instance;
- the .NET 8 SDK;
- a published migration tool folder containing `Migrate.exe` and `Nevnet.Sitecore.Migration.Sdk.dll`;
- the target-side `Migrate-Data.ps1` script;
- access to run that script in a PowerShell process with the target Sitecore application loaded.

The examples use Windows PowerShell and the published `net8.0` `Migrate.exe`. The same host can be invoked as `dotnet Migrate.dll`.

## 1. Pull the source corpus

Run a complete serialization pull from the Sitecore project that contains your module configuration:

```powershell
dotnet sitecore ser pull
```

Sitecore uses the configured module files to decide which items to serialize. You can limit a pull to named modules when that is intentional:

```powershell
dotnet sitecore ser pull -i Foundation.Content Feature.Navigation Project.Website
```

The migration tool recursively scans physical `.yml` and `.yaml` files beneath the source directory. It ignores `.scindex`, so provide a directory that contains the complete corpus needed by the migration.

If the Sitecore CLI is not configured yet, follow the official [Sitecore serialization command documentation](https://doc.sitecore.com/xp/en/developers/101/developer-tools/the-cli-serialization-command.html). Authentication and environment selection depend on the project.

## 2. Create the plugin project

Create a directory for the migration code:

```powershell
New-Item -ItemType Directory -Path .\Migration.Project
Set-Location .\Migration.Project
```

Copy `Nevnet.Sitecore.Migration.Sdk.dll` from the published migration tool into a local `tools` directory, then create `Migration.Project.csproj`:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <LangVersion>11.0</LangVersion>
    <Nullable>disable</Nullable>
    <ImplicitUsings>disable</ImplicitUsings>
  </PropertyGroup>

  <ItemGroup>
    <Reference Include="Nevnet.Sitecore.Migration.Sdk">
      <HintPath>tools\Nevnet.Sitecore.Migration.Sdk.dll</HintPath>
      <Private>true</Private>
    </Reference>
    <PackageReference Include="System.Text.Json" Version="10.0.6" />
  </ItemGroup>
</Project>
```

Migration code references only the SDK API. The `System.Text.Json` package supplies the SDK's runtime compatibility dependency when the SDK is consumed as a raw DLL. The plugin does not need Runtime, YAML, the CLI, Sitecore assemblies, or dependency-injection packages.

If a project must target `net481`, change `TargetFramework` to `net481`. The package dependency supplies the `ValueTask` compatibility assemblies required by .NET Framework. The same source can then run under the published `net481` host.

## 3. Add a migration entry

Create `CopyContent.cs`:

```csharp
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Instructions;
using Nevnet.Sitecore.Migration.Sdk.Plugins;
using System.Threading;
using System.Threading.Tasks;

public static class CopyContent
{
    [MigrationEntry("CopyContent", Description = "Copy the website content tree")]
    public static async Task RunAsync(
        IMigrationJob job,
        CancellationToken cancellationToken)
    {
        var source = job.Repositories.Get("source");
        var query = ItemQuery.Create()
            .Path("/sitecore/content/Example/Home")
            .Build();

        var results = source.ExecuteQuery(query);

        foreach (var current in results)
        {
            var fields = await current.GetFieldsAsync(
                cancellationToken: cancellationToken);

            var projected = fields
                .Project()
                .Latest()
                .NormalizeToLatest()
                .Build();

            job.Instructions.CreateItemWithFields(
                current.Item,
                projected);
        }
    }
}
```

The attribute name becomes the entry name and the output filename. This example generates `CopyContent.ndjson`.

The query reads metadata from the in-memory index. `GetFieldsAsync` loads field data only when the loop reaches an item. The field cache is automatic.

## 4. Build and inspect the plugin

Build the project:

```powershell
dotnet build .\Migration.Project.csproj -c Debug
```

Ask the published executable to list its entries:

```powershell
& "C:\tools\migration\net8.0\Migrate.exe" entries `
  -a ".\bin\Debug\net8.0\Migration.Project.dll"
```

You should see `CopyContent` with a valid signature. The required method signature is:

```csharp
public static Task MethodName(
    IMigrationJob job,
    CancellationToken cancellationToken)
```

The method may be declared `async`.

## 5. Validate and generate instructions

Use `--check` first. It validates the plugin, output names, source repository, and index without invoking migration code or publishing NDJSON:

```powershell
$tool = "C:\tools\migration\net8.0\Migrate.exe"
$source = "D:\Projects\Example\items"
$plugin = ".\bin\Debug\net8.0\Migration.Project.dll"
$output = ".\migration-output"

& $tool generate `
  -s $source `
  -a $plugin `
  -e CopyContent `
  -o $output `
  --check
```

Generate the file after the check succeeds:

```powershell
& $tool generate `
  -s $source `
  -a $plugin `
  -e CopyContent `
  -o $output
```

Each line in `migration-output\CopyContent.ndjson` is one JSON instruction. The file is staged and atomically published after the entry completes successfully.

You can run several entries in one process. They execute in the order supplied and share the repositories and field cache:

```powershell
& $tool generate `
  -s $source `
  -a $plugin `
  -e "Templates,Renderings,Content,Media" `
  -o $output
```

## 6. Make the NDJSON reachable

The target script accepts either a local file path visible to the target CM server or an HTTP/HTTPS URL.

### Option A: copy the file to the target server

Copy the NDJSON to a location readable by the Sitecore process and use `-Path`:

```powershell
.\Migrate-Data.ps1 `
  -Path "D:\Migration\CopyContent.ndjson" `
  -Database master `
  -DryRun
```

### Option B: upload the file

Upload the NDJSON to an HTTPS location the target CM can read. The URL must return the raw NDJSON file without interactive authentication or an HTML download page:

```powershell
.\Migrate-Data.ps1 `
  -Url "https://files.example.com/migrations/CopyContent.ndjson" `
  -Database master `
  -DryRun
```

Generated files can contain source field values. Choose an endpoint and retention policy appropriate for that content.

### Option C: use a temporary Cloudflare Quick Tunnel

Start a local static file server from a separate terminal:

```powershell
py -m http.server 8080 --directory .\migration-output
```

Then start `cloudflared`:

```powershell
cloudflared tunnel --url http://localhost:8080
```

`cloudflared` prints a random `https://...trycloudflare.com` address. Append the encoded filename:

```text
https://example-random-name.trycloudflare.com/CopyContent.ndjson
```

Keep both processes running while Sitecore downloads the file. Quick Tunnel addresses change when restarted and are intended for temporary development or testing. See Cloudflare's official [Quick Tunnels documentation](https://developers.cloudflare.com/cloudflare-one/networks/connectors/cloudflare-tunnel/do-more-with-tunnels/trycloudflare/).

## 7. Dry-run and apply on the target

Run the script in a PowerShell context where the target Sitecore application is loaded. Start with `-DryRun`:

```powershell
.\Migrate-Data.ps1 `
  -Url "https://example-random-name.trycloudflare.com/CopyContent.ndjson" `
  -Database master `
  -DryRun `
  -VerboseOutput
```

Review warnings and the proposed changes. Apply the migration by running the same command without `-DryRun`:

```powershell
.\Migrate-Data.ps1 `
  -Url "https://example-random-name.trycloudflare.com/CopyContent.ndjson" `
  -Database master `
  -VerboseOutput
```

The script also accepts `-Path` for local files and embedded NDJSON for exceptional cases.

## Media blobs

Media field snapshots contain a blob sentinel. Resolve it before emitting the field update:

```csharp
var fields = await current.GetFieldsAsync(
    cancellationToken: cancellationToken);

var projected = fields
    .Project()
    .Latest()
    .NormalizeToLatest()
    .Build();

var withBlobUrls = await projected.ResolveBlobSentinelsAsync(
    current,
    cancellationToken);

job.Instructions.CreateItemWithFields(current.Item, withBlobUrls);
```

When applying media instructions, pass the source Sitecore download endpoint and database expected by your environment:

```powershell
.\Migrate-Data.ps1 `
  -Url $instructionUrl `
  -Database master `
  -SourceDownloadHost "https://source-cm.example.com" `
  -SourceDatabase master `
  -DryRun
```

Use `-ForceBlobUpdate` when the target blob must be replaced even when the current MD5 appears to match.

## Next steps

- Read the [Migration Authoring Reference](AUTHORING-REFERENCE.md) for the complete API and CLI surface.
- Use a persisted protobuf index when repeated YAML scans become significant.
- Use a job file when a migration needs several repositories or checked-in host configuration.
- Add a field-cache memory cap for very large runs if process memory becomes a concern.
