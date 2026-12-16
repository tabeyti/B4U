# Testing Guide

This guide covers the current B4U test baseline after the Avalonia 12 migration.

## Overview

B4U uses xUnit v3 for tests and `Avalonia.Headless.XUnit` for anything that needs the Avalonia dispatcher or visual tree.

The important migration rule is simple:

- use `[Fact]` for normal unit tests,
- use `[AvaloniaFact]` for tests that touch dispatcher-bound UI objects such as `TreeDataGrid` sources, views, or selection models.

## Test Project

| Project | Purpose |
| --- | --- |
| `src/B4U.Tests/` | Unit, integration, and Avalonia headless tests |

## Framework Baseline

- `xunit.v3`
- `Avalonia.Headless.XUnit`
- `ReactiveUI.Avalonia`
- `Avalonia.Themes.Fluent` for headless view setup

`src/B4U.Tests/TestApp.cs` declares the Avalonia test application and uses a module initializer to bootstrap ReactiveUI before tests run.

## Choosing `[Fact]` vs `[AvaloniaFact]`

Use `[Fact]` when the test only exercises pure ViewModel or service logic and does not construct dispatcher-bound controls or sources.

Use `[AvaloniaFact]` when the test:

- creates a view,
- creates or mutates a `TreeDataGrid` source,
- relies on `Dispatcher.UIThread`,
- exercises code that posts work back to the Avalonia dispatcher,
- constructs a ViewModel that creates UI-thread-bound grid sources during initialization.

Create menu items and icons directly inside an `[AvaloniaFact]`. A plain `[Fact]` that calls `Dispatcher.UIThread.Invoke` can block indefinitely between headless sessions because no dispatcher loop is guaranteed to be running.

## Example Patterns

### Plain unit test

```csharp
public sealed class SomeServiceTests
{
    [Fact]
    public async Task DoSomething_WithValidInput_ReturnsExpectedResult()
    {
        var logger = new Mock<ILogger>();
        var service = new SomeService(logger.Object);

        var result = await service.DoSomethingAsync("input");

        Assert.NotNull(result);
    }
}
```

### Avalonia dispatcher test

```csharp
public sealed class SomeToolTests
{
    [AvaloniaFact]
    public async Task Refresh_WhenActivated_UpdatesGridSource()
    {
        var vm = new SomeToolViewModel(/* test doubles */);

        await vm.RefreshCommand.Execute();

        Assert.NotNull(vm.ItemsSource);
    }
}
```

## Test Doubles

Avoid shelling out to real Perforce binaries in routine unit tests.

Preferred options:

- mock an interface you own,
- add targeted override hooks specifically for testability,
- use `src/B4U.Tests/Stubs/StubPerforceService.cs` when a concrete `PerforceService` instance is required but command execution should stay inert.

Functional tests that require a live Perforce workspace are a separate category and require explicit user permission before execution.

## Categories

Functional tests must be marked:

```csharp
[Trait("Category", "Functional")]
```

Use additional traits when they help target a suite, but `Functional` is the one that matters operationally because routine runs exclude it.

## Running Tests

Default local command:

```powershell
.\scripts\b4u.ps1 -Task Test
```

Focused test run:

```powershell
.\scripts\b4u.ps1 -Task Test -Filter "FullyQualifiedName~ToolPaletteViewModelTests"
```

The script uses isolated `.scratch` artifacts, excludes `Category=Functional` by default, keeps hang blame enabled, and stops stale test runner processes before starting.

Build-only validation:

```powershell
.\scripts\b4u.ps1 -Task Build -Project App
.\scripts\b4u.ps1 -Task Build -Project Tests
.\scripts\b4u.ps1 -Task Build -Project Solution
```

The default run uses local, non-functional tests. Ask for permission before including the functional category because it can use live Perforce or Swarm resources.

After building the solution, add `-NoBuild` to run the tests from the same configuration and artifacts directory without restoring or compiling again.

Raw `dotnet test` is a fallback for script debugging or unusual environments. If you use it, keep isolated artifacts, serial builds, disabled build servers, `UsedAvaloniaProducts=`, and hang blame:

```powershell
$env:DOTNET_CLI_HOME=(Join-Path (Get-Location) '.dotnet-home')
$env:AVALONIA_TELEMETRY_OPTOUT='1'
dotnet test src\B4U.Tests\B4U.Tests.csproj -nologo --no-restore -m:1 --disable-build-servers --artifacts-path .scratch -p:UsedAvaloniaProducts= --blame-hang --blame-hang-timeout 60s --filter "Category!=Functional"
```

## Best Practices

- Keep ViewModels UI-framework agnostic, but acknowledge that some grid-backed construction paths are dispatcher-bound in Avalonia 12.
- Prefer focused tests over broad shell-level tests.
- Do not use plain `[Fact]` for `TreeDataGrid`-backed tests just because it "seems to pass" on one machine.
- When test-only hooks are added to production code, annotate them with a comment explaining the test need.
- Keep functional/live-Perforce validation separate from routine local verification.

## Windows Desktop Smoke Test

`scripts/verify-desktop.ps1` uses Windows UI Automation to launch B4U with an isolated user-settings folder, open Settings from the application menu, cancel it, and verify that the main window remains available. The fixture has no Perforce connection and uses a retired animation value to exercise startup migration. Use the same test against a built executable or an extracted release executable.

```powershell
.\scripts\b4u.ps1 -Task Build -Project App
powershell.exe -NoProfile -File .\scripts\verify-desktop.ps1 -Capture
```

Run in an interactive Windows session. With `-Capture`, keep the B4U window unobstructed. The script records the main window (`main.png`) and Settings (`settings.png`) and prints the run folder under `.scratch/desktop-smoke/`. Inspect the image for visual requirements. The script checks interaction and window state. It does not compare pixels.

### Extending Verification

- Keep B4U's root agent instructions short and link to scoped guidance. Current Claude Code can read `AGENTS.md` directly. UVtools keeps project and build guidance together, and Semi.Avalonia publishes an on-demand theme reference. Beutl exposes a separate automation surface for app users. [Claude Code project instructions](https://code.claude.com/docs/en/overview), [UVtools contributor guidance](https://github.com/sn4k3/UVtools/blob/master/CLAUDE.md), [Semi.Avalonia AI assistants](https://github.com/irihitech/Semi.Avalonia#ai-assistants), [Beutl AI agents](https://github.com/b-editor/beutl#ai-agents)
- Prefer headless tests for bindings, commands, layout, and input. For native windows, popups, focus, or accessibility, extend the Windows smoke script with stable automation IDs and assertions. Avalonia also documents Appium for real-window automation on Windows and macOS. [Avalonia testing guide](https://docs.avaloniaui.net/docs/testing/)
- For predictable rendering, collect headless frame baselines by OS and theme and keep failure-only image diffs. Devolutions' Avalonia controls use platform-specific baselines and focused visual test commands. [Devolutions visual regression testing](https://github.com/Devolutions/avalonia-extensions#testing)
