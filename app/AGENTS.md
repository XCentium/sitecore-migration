# Repository Guidelines

## Project Structure & Module Organization
Source lives in three project folders under `app`:
- `Core` for the shared migration model, fluent instruction engine, and host-agnostic task handlers.
- `Yaml` for the YAML-backed source repository and index builder.
- `Cli` for the console host and command wiring.

The active build is command-line driven with three commands: `restore-db`, `generate-instructions`, and `build-index`. Keep notes and parity references in `Notes` so they stay near the active code but out of the executable surface.

## Build, Test, and Development Commands
- `dotnet restore .\Nevnet.Sitecore.Migration.sln` restores packages from `nuget.org`.
- `dotnet build .\Nevnet.Sitecore.Migration.sln -c Debug` compiles the solution and regenerates `Cli\bin\Debug\net481\Migrate.exe`.
- `dotnet build .\Nevnet.Sitecore.Migration.sln -c Release` produces the Release output under the `Cli` project folder.
- `Migrate.exe` runs the CLI; pass the required command-line arguments for the selected command before executing it.
- `--provider` defaults to `yaml` for the source-driven commands. The CLI selects a provider-neutral source adapter by name instead of binding directly to YAML creation code.
- `--download-host` is a path-scoped default for media/blob URL projection. Custom generator code can override it with `WithDownloadHost(...)` on the current path.
- `--plugin-assembly` and `--entry-point` are the extension hooks for custom generator methods that receive and return an `InstructionGenerator`, or return `Task<InstructionGenerator>` for async setup. If `--plugin-assembly` is omitted, the CLI checks already-loaded AppDomain assemblies and then a local `plugins` folder for attributed entry points.
- The repo includes `app/Tests` as a sample plugin-style assembly that references `Nevnet.Sitecore.Migration` and uses `[MigrationEntry]`.
- The source repositories are async all the way. YAML uses async file streams for reads and writes on `net481`; avoid adding sync file I/O back into the provider layer.
- The current ship target is still `net481`; .NET 8 and single-file packaging are deferred to a later session so the current CLI can ship as-is.

## Coding Style & Naming Conventions
Use four-space indentation and braces on their own lines to match the existing code. Prefer `PascalCase` for public types and methods, `camelCase` for locals, and keep async entry points returning `Task`. Use `var` when the inferred type is obvious. Keep `using` directives sorted alphabetically. Prefer async end-to-end provider access and avoid new sync repository/file APIs.

## Testing Guidelines
We do not yet ship automated tests; validate changes by running the command that exercises the code path and reviewing generated artifacts. Document manual test steps in the PR. When adding automated coverage, follow the `*Tests` naming convention and add the project to the solution.

## Commit & Pull Request Guidelines
Use short imperative commit messages such as `Instructions: add index cache`. Each PR should link the related ticket, describe the motivation, call out any command-line prerequisites, and mention how to validate the change locally.

## Configuration & Security Tips
Pass secrets and environment-specific values on the command line or through your own wrapper script, and keep them out of source control. The `restore-db` command expects an admin SQL connection string with permission to drop and create databases. The current source set is the folder passed to `--source`, typically `./items`. The source-driven commands accept `--provider` / `-p`; `yaml` is the default and only implemented provider today. Ignore `.module.json` files unless a task explicitly requires them. The Release publish artifact currently lives under `Cli\bin\Release\net481\publish\Migrate.exe`. Keep `Nevnet.Sitecore.Migration` as a separate referenceable library so plugin authors can compile against it.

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
