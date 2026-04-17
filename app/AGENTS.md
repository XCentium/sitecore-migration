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
- `--provider` defaults to `yaml` for the source-driven commands.

## Coding Style & Naming Conventions
Use four-space indentation and braces on their own lines to match the existing code. Prefer `PascalCase` for public types and methods, `camelCase` for locals, and keep async entry points returning `Task`. Use `var` when the inferred type is obvious. Keep `using` directives sorted alphabetically.

## Testing Guidelines
We do not yet ship automated tests; validate changes by running the command that exercises the code path and reviewing generated artifacts. Document manual test steps in the PR. When adding automated coverage, follow the `*Tests` naming convention and add the project to the solution.

## Commit & Pull Request Guidelines
Use short imperative commit messages such as `Instructions: add index cache`. Each PR should link the related ticket, describe the motivation, call out any command-line prerequisites, and mention how to validate the change locally.

## Configuration & Security Tips
Pass secrets and environment-specific values on the command line or through your own wrapper script, and keep them out of source control. The `restore-db` command expects an admin SQL connection string with permission to drop and create databases. The current source set is the folder passed to `--source`, typically `./items`. The source-driven commands accept `--provider` / `-p`; `yaml` is the default and only implemented provider today. Ignore `.module.json` files unless a task explicitly requires them.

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
