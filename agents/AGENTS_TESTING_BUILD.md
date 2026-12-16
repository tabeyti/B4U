# B4U Agent Guide: Testing, Validation, and Build Environment

Load this file when work touches tests, validation, build commands, local environment setup, CI-like validation, native bridge setup, or known agent environment workarounds.

## Testing and validation

References:

- https://github.com/AvaloniaUI/Avalonia
- https://docs.avaloniaui.net/docs/concepts/headless/

Rules:

- All production code should be covered by unit tests.
- xUnit is required.
- UI tests must use Avalonia Headless with xUnit integration.
- Unit-test ViewModels and Domain services.
- Use integration tests for parsing, IO, and docking layout persistence.
- If overrides need to be added to a ViewModel, service, or other type to make it testable, add a comment above those additions explaining that they exist for testing.
- Perforce progress features must be validated against a live workspace with real server callbacks. Mock-only validation is insufficient for phase/message behavior.
- For reconcile/sync progress work, prefer capturing native callback payloads or running against a seeded workspace with offline edits, adds, deletes, and move candidates.

## Test framework

- Use xUnit v3.
- Use `Avalonia.Headless.XUnit` for UI-dependent tests.
- Use `[Fact]` for standard unit tests.
- Use `[AvaloniaFact]` for tests requiring the Avalonia UI thread.
- `[AvaloniaFact]` automatically runs tests on the UI thread with a running dispatcher. No helper is needed.
- ReactiveUI is initialized through `ModuleInitializer` in `TestApp.cs` before any tests run.

## Functional tests

- Functional tests require explicit user permission before running.
- Do not run functional tests automatically or as part of routine test execution.
- Mark all functional test classes with `[Trait("Category", "Functional")]`.
- Functional tests may require live Perforce connections, seeded workspaces, or external resources that are not available in all environments.

## Running tests

Use the project PowerShell script for local validation. It always builds into an isolated artifacts directory so Visual Studio design-time builds and running app instances do not lock CLI output.

```powershell
.\scripts\b4u.ps1 -Task Test
```

Default test runs exclude functional tests through `-Filter "Category!=Functional"` and use `--blame-hang --blame-hang-timeout 60s`.
The script also stops stale `testhost`, `B4U.Tests`, and `dotnet` test runner processes before starting a test run.

Focused tests:

```powershell
.\scripts\b4u.ps1 -Task Test -Filter "FullyQualifiedName~FileContextMenuServiceTests|FullyQualifiedName~SelectionPathResolverTests"
```

Build app, tests, or solution:

```powershell
.\scripts\b4u.ps1 -Task Build -Project App
.\scripts\b4u.ps1 -Task Build -Project Tests
.\scripts\b4u.ps1 -Task Build -Project Solution
```

Run the app from isolated build output:

```powershell
.\scripts\b4u.ps1 -Task Run
```

Smoke-run the app without leaving it open:

```powershell
.\scripts\b4u.ps1 -Task Run -RunSmokeSeconds 5
```

## Diagnostic iteration workflow

When the user reports an interactive/runtime issue that is not immediately diagnosable from code or tests, prefer this flow:

- Add targeted diagnostics around the suspected subsystem before attempting speculative fixes. Log enough state to reconstruct the operation sequence, object ownership, IDs, counts, selected/active items, and exception context.
- Build after adding diagnostics so the user is never asked to reproduce against unverified code.
- If the operation can be safely reproduced by the agent, run the app with `.\scripts\b4u.ps1 -Task Run` or a focused smoke run and exercise the scenario.
- If the operation requires user interaction or local context the agent cannot safely perform, ask the user to reproduce the exact operation in the app once and report back after the crash or bad behavior occurs.
- After either agent-run or user-run reproduction, inspect development logs under `%USERPROFILE%\.b4u\dev\logs`.
- Use the logs to identify the failing state transition, then either implement the fix or add narrower diagnostics and repeat the loop.
- Do not stop after adding diagnostics unless reproduction is impossible without user action. State exactly what operation the user should perform and that the next step is log analysis from `%USERPROFILE%\.b4u\dev\logs`.

PowerShell log inspection examples:

```powershell
Get-ChildItem "$env:USERPROFILE\.b4u\dev\logs" | Sort-Object LastWriteTime -Descending | Select-Object -First 5
Get-Content "$env:USERPROFILE\.b4u\dev\logs\<latest-log-file>" -Tail 300
Select-String -Path "$env:USERPROFILE\.b4u\dev\logs\*.log" -Pattern "Dock|Exception|Error|Failed" | Select-Object -Last 100
```

An unfiltered run includes functional tests. Use it only with a live Perforce workspace and explicit user permission:

```powershell
.\scripts\b4u.ps1 -Task Test -Filter ""
```

Additional rules:

- Test builds compile their project references. Use one focused or full test run per relevant code state. For CI or an already validated solution build, add `-NoBuild` with the same configuration and artifacts path.
- Use the script instead of raw `dotnet build` or `dotnet test` unless debugging the script itself.
- Do not run build and test commands in parallel. They share the default `.scratch` artifacts path and compiler/testhost file locks will collide. Run script commands sequentially unless you intentionally pass separate `-ArtifactsPath` values.
- Keep `--blame-hang --blame-hang-timeout 60s` on test commands when running raw `dotnet test`.
- Tests that create ViewModels with TreeDataGrid sources use `[AvaloniaFact]` to ensure dispatcher thread access. This is required in Avalonia 12+.

## Local build environment

- Respect `global.json`; the repo is pinned to .NET SDK `11.0.100`.
- On WSL/Linux, if distro packages do not provide the required SDK cleanly, use this proven bootstrap path:

```bash
curl -sSL https://dot.net/v1/dotnet-install.sh -O
chmod +x ./dotnet-install.sh
./dotnet-install.sh --channel 11.0
export PATH="$PATH:$HOME/.dotnet"
```

Use a repo-local CLI home to avoid profile/first-run conflicts:

```powershell
$env:DOTNET_CLI_HOME=(Join-Path (Get-Location) '.dotnet-home')
```

```bash
export DOTNET_CLI_HOME="$PWD/.dotnet-home"
```

Opt out of Avalonia build telemetry during CLI builds:

```powershell
$env:AVALONIA_TELEMETRY_OPTOUT='1'
```

```bash
export AVALONIA_TELEMETRY_OPTOUT=1
```

Reason: Avalonia's `AvaloniaStatsTask` may fail with `UnauthorizedAccessException` when writing `%LOCALAPPDATA%\AvaloniaUI\BuildServices\buildtasks.log`. On Linux, the same opt-out avoids writes under `~/.local/share/AvaloniaUI/BuildServices/`.

If telemetry still runs or fails in this environment, disable the stats task for CLI validation by adding:

```text
-p:UsedAvaloniaProducts=
```

Reason: `Avalonia.BuildServices.targets` only runs `AvaloniaStatsTask` when `$(UsedAvaloniaProducts) != ''`.

Run builds serially and disable shared build servers:

```text
-m:1 --disable-build-servers
```

Reason: parallel builds in this repo can lock `obj\Debug\net11.0\*.cache`, `Resources.Inputs.cache`, or Roslyn outputs in `B4U.Tests`.

When Visual Studio may be open on this solution, use `scripts/b4u.ps1`. If you must run raw commands, use a repo-local SDK artifacts path from the first CLI validation attempt:

```powershell
$env:DOTNET_CLI_HOME=(Join-Path (Get-Location) '.dotnet-home')
$env:AVALONIA_TELEMETRY_OPTOUT='1'
dotnet restore B4U.slnx -nologo -m:1 --disable-build-servers --artifacts-path .scratch -p:UsedAvaloniaProducts=
dotnet build B4U.slnx -nologo --no-restore -m:1 --disable-build-servers --artifacts-path .scratch -p:UsedAvaloniaProducts=
```

```bash
export DOTNET_CLI_HOME="$PWD/.dotnet-home"
export AVALONIA_TELEMETRY_OPTOUT=1
dotnet restore B4U.slnx -nologo -m:1 --disable-build-servers --artifacts-path .scratch -p:UsedAvaloniaProducts=
dotnet build B4U.slnx -nologo --no-restore -m:1 --disable-build-servers --artifacts-path .scratch -p:UsedAvaloniaProducts=
```

Reason: Visual Studio design-time builds can hold locks under normal project `bin/` and `obj/`. `--artifacts-path .scratch` keeps CLI build output isolated and project-scoped under the repo root. Run the matching restore first because `--no-restore` builds need `project.assets.json` generated for the same artifacts path. Do not use relative `BaseIntermediateOutputPath=.scratch/obj/` or `BaseOutputPath=.scratch/bin/`; those create project-local `.scratch` folders that can be included by SDK compile globs and cause duplicate generated assembly attributes.

Linux native bridge builds require:

- `g++`
- `pkg-config`
- `libssl-dev`
- `libcurl4-openssl-dev`
- `curl`
- `tar`
- `unzip`

On Linux, bootstrap the native bridge before building managed projects:

```bash
./native/setup.sh --perforce-release-version r25.2
./native/build.sh
```

Prefer `--no-restore` for normal validation when package assets are already present. In this environment, `dotnet restore` on `B4U.csproj` or `B4U.slnx` can fail during restore graph evaluation without surfacing a useful diagnostic.

## Known-good build commands

Preferred:

```powershell
.\scripts\b4u.ps1 -Task Build -Project App
.\scripts\b4u.ps1 -Task Build -Project Tests
.\scripts\b4u.ps1 -Task Test -Filter "FullyQualifiedName~FileContextMenuServiceTests|FullyQualifiedName~SelectionPathResolverTests"
```

Raw fallback app build:

```powershell
$env:DOTNET_CLI_HOME=(Join-Path (Get-Location) '.dotnet-home')
$env:AVALONIA_TELEMETRY_OPTOUT='1'
dotnet restore src\B4U\B4U.csproj -nologo -m:1 --disable-build-servers --artifacts-path .scratch -p:UsedAvaloniaProducts=
dotnet build src\B4U\B4U.csproj -nologo --no-restore -m:1 --disable-build-servers --artifacts-path .scratch -p:UsedAvaloniaProducts=
```

Raw fallback focused tests:

```powershell
$env:DOTNET_CLI_HOME=(Join-Path (Get-Location) '.dotnet-home')
$env:AVALONIA_TELEMETRY_OPTOUT='1'
dotnet restore src\B4U.Tests\B4U.Tests.csproj -nologo -m:1 --disable-build-servers --artifacts-path .scratch -p:UsedAvaloniaProducts=
dotnet test src\B4U.Tests\B4U.Tests.csproj -nologo --no-restore -m:1 --disable-build-servers --artifacts-path .scratch -p:UsedAvaloniaProducts= --blame-hang --blame-hang-timeout 60s --filter "FullyQualifiedName~FileContextMenuServiceTests|FullyQualifiedName~SelectionPathResolverTests"
```

```bash
dotnet restore src/B4U/B4U.csproj -nologo -m:1 --disable-build-servers --artifacts-path .scratch -p:UsedAvaloniaProducts=
dotnet build src/B4U/B4U.csproj -nologo --no-restore -m:1 --disable-build-servers --artifacts-path .scratch -p:UsedAvaloniaProducts=
dotnet build src/B4U.Tests/B4U.Tests.csproj -nologo --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts=
```

## Agent sandbox permission workarounds

- If `git add` or `git commit` fails with `Unable to create '.git/index.lock': Permission denied`, retry the same command with escalated permissions immediately.
- If `scripts\b4u.ps1` fails only because PowerShell says script execution is disabled, retry the same script with escalated permissions instead of switching to raw `dotnet` commands.
- Do not burn extra investigation calls on these known sandbox behaviors.
