# B4U.Seeding Agent Guide

This project owns the replayable Unreal-to-Perforce seed workflow used for functional testing.

## Goal

Keep `B4U.Seeding` able to:

- seed the configured two-depot Unreal dataset
- verify the resulting Perforce state
- clean it up deterministically
- be rerun by an agent without tribal knowledge

Do not reintroduce synthetic content/history seeding unless the owner explicitly asks for it.

Cleanup is namespace-scoped. Treat `cleanup` as a sweep for every depot, workspace, user, pending changelist, and stream topology the seeder created for that namespace, even if the manifest is missing or stale.

## Build

Use the repo-local .NET environment described by the repo root guide.

Known-good PowerShell pattern:

```powershell
$env:DOTNET_CLI_HOME=(Join-Path (Get-Location) '.dotnet-home')
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1'
$env:AVALONIA_TELEMETRY_OPTOUT='1'
dotnet build src\B4U.Seeding\B4U.Seeding.csproj -nologo --no-restore -m:1 --disable-build-servers
```

For `B4U.Tests`, disable the Avalonia stats target during isolated test-project builds:

```powershell
dotnet build src\B4U.Tests\B4U.Tests.csproj -nologo --no-restore -m:1 --disable-build-servers /p:BuildProjectReferences=false /p:UsedAvaloniaProducts=
```

## Run

Sample commands:

```powershell
dotnet run --project src/B4U.Seeding -- seed --config src/B4U.Seeding/seedsettings.json
dotnet run --project src/B4U.Seeding -- verify --config src/B4U.Seeding/seedsettings.json
dotnet run --project src/B4U.Seeding -- cleanup --config src/B4U.Seeding/seedsettings.json
dotnet run --project src/B4U.Seeding -- revision-graph-fixture --config src/B4U.Seeding/seedsettings.json
dotnet run --project src/B4U.Seeding -- project-fixture --config src/B4U.Seeding/seedsettings.json --namespace b4u-project-fixture
```

Useful overrides:

- `--git-repo`
- `--lower-tag`
- `--upper-tag`
- `--history-mode`
- `--max-replay-commits`
- `--dry-run`

The `revision-graph-fixture` verb creates one namespace-scoped stream depot/mainline stream/workspace and submits `RevisionGraphPerf/history-200.txt` 200 times for Revision Graph UI profiling.

The `resolve-fixture` verb creates one namespace-scoped local depot plus main/conflict workspaces, then leaves multiple edit/edit content conflicts open in one pending changelist for Resolve tool demos and functional validation.

The `project-fixture` verb creates one namespace-scoped stream depot with a compact project stream topology and a branched file history suitable for the Stream Graph and Revision Graph tools. It is designed to use fewer Perforce clients and depots than the Unreal replay seed.

## Validation

Minimum validation after changes:

1. Build `B4U.Seeding`.
2. Build `B4U.Tests` with `/p:UsedAvaloniaProducts=`.
3. Run targeted seeder tests.
4. If Perforce access is available, run `seed`, then `verify`, then `cleanup`.

Generated artifacts land under the configured output directory as:

- `seed-manifest.json`
- `seed-report.json`
- `verify-report.json`
- `cleanup-report.json`

## Git and Perforce Expectations

- The seeder reads a local Unreal checkout. It does not clone Unreal.
- Git access should always use command-scoped safe-directory handling for `C:\src\example-game`.
- Perforce mutations must go through `B4U.Perforce` helpers; do not shell out to `p4`.
- Replay commits should stay chronological and deterministic.
- If you change config/schema/behavior, update docs and sample config in the same change.
