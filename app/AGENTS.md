# Repository Guidelines

## Project Structure & Module Organization
Source lives in five project folders under `app`:
- `Sdk` for the public plugin SDK and source contracts.
- `Core` for the runtime builder, instruction serialization, and host-agnostic execution APIs. Runtime code lives in the `Runtime` folder and hosting code lives in `Hosting`.
- `Yaml` for the YAML-backed source repository and index builder.
- `Cli` for the console host and command wiring.
- `Tests` for the sample plugin-style assembly and regression coverage.

The active build is `Migrate.exe` for `generate-instructions` and `build-index`, but the same runtime can also be embedded from hosts such as LINQPad. Keep notes and parity references in `Notes` so they stay near the active code but out of the executable surface.

## Build, Test, and Development Commands
- `dotnet restore .\Nevnet.Sitecore.Migration.sln` restores packages from `nuget.org`.
- `dotnet build .\Nevnet.Sitecore.Migration.sln -c Debug` compiles the solution and regenerates `Cli\bin\Debug\net481\Migrate.exe` and `Cli\bin\Debug\net8.0\Migrate.dll`.
- `dotnet publish .\Cli\Nevnet.Sitecore.Migration.Cli.csproj -c Release -f net481` produces `Cli\bin\Release\net481\publish\`.
- `dotnet publish .\Cli\Nevnet.Sitecore.Migration.Cli.csproj -c Release -f net8.0` produces `Cli\bin\Release\net8.0\win-x64\publish\`.
- Visual Studio publish profiles live in `Cli\Properties\PublishProfiles\`; the `net8.0` profile is framework-dependent single-file.
- `dotnet build .\Nevnet.Sitecore.Migration.sln -c Release` produces the Release output under the `Cli` project folder.
- `Migrate.exe` runs the source-driven CLI; pass the required command-line arguments for the selected command before executing it. `generate-instructions` is batch-oriented and writes one `.ndjson` file per `--entry-point` into the `--output-folder`, defaulting to the current working directory when omitted. `--entry-point` can be repeated or comma-delimited.
- `Nevnet.Sitecore.Migration.Runtime` is the runtime namespace inside the `Nevnet.Sitecore.Migration` assembly and exposes `GenerateInstructionsAsync(...)` and `BuildIndexAsync(...)` for direct host embedding.
- `--provider` defaults to `yaml` for the source-driven commands. The CLI is a Generic Host app and binds YAML setting overrides from `Cli/appsettings.json` using the options pattern. Built-in YAML defaults are used when no config file is present.
- `--plugin-assembly` and `--entry-point` are the extension hooks for custom generator methods that receive `IMigrationBuilder`. `generate-instructions` defaults `--output-folder` to the current working directory and requires at least one `--entry-point`. `--entry-point` can be repeated or comma-delimited. If `--plugin-assembly` is omitted, the CLI checks already-loaded AppDomain assemblies and then a local `plugins` folder for attributed entry points. The LINQPad/session path should build or load the source index first, then generate from the session.
- The repo includes `app/Tests` as a sample plugin-style assembly that references `Nevnet.Sitecore.Migration` and uses `[MigrationEntry]`.
- The source repositories are async all the way. YAML targets `netstandard2.0` and uses async file streams for reads and writes; avoid adding sync file I/O back into the provider layer.
- The current ship target is multi-targeted `net481;net8.0`; keep the public plugin SDK isolated in `Sdk`.
- Keep source selection and target routing separate in the fluent API. `First()`, `Latest()`, and `Published(...)` select source versions; `NormalizeToFirst()`, `NormalizeToLatest()`, `NormalizeToPublished()`, and `NormalizeToVersion(int, bool exactMatchOnly = false, bool keepPaddedVersions = false)` route the target version. First/Latest target routing may create only an initial target version; numeric routing is the only path that pads multiple versions. `NormalizeToPublished()` must warn and skip when no publish-valid target version exists.
- Versioned maps may carry internal routing metadata (`__SrcLang`, `__SrcVer`, `__TargetExactMatchOnly`, `__KeepPaddedVersions`). Keep these keys in the NDJSON map and ignore them during field writes.
- Blob-backed fields are represented by an internal sentinel in NDJSON and resolved by the target-side script using runtime source host/database settings. Do not reintroduce download-host plumbing into the CLI surface.

## Coding Style & Naming Conventions
Use four-space indentation and braces on their own lines to match the existing code. Prefer `PascalCase` for public types and methods, `camelCase` for locals, and keep async entry points returning `Task`. Use `var` when the inferred type is obvious. Keep `using` directives sorted alphabetically. Prefer async end-to-end provider access and avoid new sync repository/file APIs.

Keep text files in this repository using CRLF line endings unless a file is already explicitly LF-only for a good reason. When editing or creating files, preserve the repo's `.gitattributes` setting (`eol=crlf`) and avoid introducing mixed endings.

## Testing Guidelines
We do not yet ship automated tests; validate changes by running the command that exercises the code path and reviewing generated artifacts. Document manual test steps in the PR. When adding automated coverage, follow the `*Tests` naming convention and add the project to the solution.

## Commit & Pull Request Guidelines
Use short imperative commit messages such as `Instructions: add index cache`. Each PR should link the related ticket, describe the motivation, call out any command-line prerequisites, and mention how to validate the change locally.

## Configuration & Security Tips
Pass secrets and environment-specific values on the command line or through your own wrapper script, and keep them out of source control. The current source set is the folder passed to `--source`, typically `./items`. The source-driven commands accept `--provider` / `-p`; `yaml` is the default and only implemented provider today. Ignore `.module.json` files unless a task explicitly requires them. The Release publish artifacts currently live under `Cli\bin\Release\`. Keep `Nevnet.Sitecore.Migration.Sdk` as the only referenceable plugin SDK for external authors.

# For Codex

## Read these first
./README.md
./V2-Refactor-Plan.md

## How to use this context
- Treat the above docs as authoritative background.
- When proposing changes, reference sections by file + heading.
- Do not retarget .NET or add packages unless explicitly asked.
- Prefer diffs over direct writes unless asked to edit files.
- The current source set is the folder passed to `--source`.
- Ignore `.module.json` files unless a task explicitly requires them.
