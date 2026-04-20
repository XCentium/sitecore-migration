# Restore Host Guidance

## Scope
This folder covers the restore utility only:
- `Nevnet.Sitecore.Restore`
- `Nevnet.Sitecore.Restore.Cli`
- `ResetDatabaseTask`

The restore host is intentionally separate from the migration host. Keep restore-specific edits local to this folder unless a change explicitly needs coordination with `Migrate`.

## Build and Publish
- `dotnet build ..\Nevnet.Sitecore.Migration.sln -c Debug` compiles the restore host and regenerates `Cli\bin\Debug\net481\Restore.exe` and `Cli\bin\Debug\net8.0\Restore.dll`.
- `dotnet publish .\Cli\Nevnet.Sitecore.Restore.Cli.csproj -c Release -f net481` produces `Cli\bin\Release\net481\publish\`.
- `dotnet publish .\Cli\Nevnet.Sitecore.Restore.Cli.csproj -c Release -f net8.0` produces `Cli\bin\Release\net8.0\win-x64\publish\`.

## Notes
- The restore host depends on SQL/DacFx and is expected to stay Windows-focused.
- Avoid importing migration plugin SDK concepts into this folder unless the restore utility explicitly needs them.

Keep text files in this repository using CRLF line endings unless a file is already explicitly LF-only for a good reason. When editing or creating files, preserve the repo's `.gitattributes` setting (`eol=crlf`) and avoid introducing mixed endings.
