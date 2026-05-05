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
| `B4U.Tests/` | Unit, integration, and Avalonia headless tests |

## Framework Baseline

- `xunit.v3`
- `Avalonia.Headless.XUnit`
- `ReactiveUI.Avalonia`
- `Avalonia.Themes.Fluent` for headless view setup

`B4U.Tests/TestApp.cs` declares the Avalonia test application and uses a module initializer to bootstrap ReactiveUI before tests run.

## Choosing `[Fact]` vs `[AvaloniaFact]`

Use `[Fact]` when the test only exercises pure ViewModel or service logic and does not construct dispatcher-bound controls or sources.

Use `[AvaloniaFact]` when the test:

- creates a view,
- creates or mutates a `TreeDataGrid` source,
- relies on `Dispatcher.UIThread`,
- exercises code that posts work back to the Avalonia dispatcher,
- constructs a ViewModel that creates UI-thread-bound grid sources during initialization.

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
- use `B4U.Tests/Stubs/StubPerforceService.cs` when a concrete `PerforceService` instance is required but command execution should stay inert.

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
dotnet test B4U.Tests\B4U.Tests.csproj -nologo --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts= --filter "Category!=Functional"
```

Linux / WSL equivalent:

```bash
dotnet test B4U.Tests/B4U.Tests.csproj -nologo --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts= --filter "Category!=Functional"
```

All tests, including functional:

```powershell
dotnet test B4U.Tests\B4U.Tests.csproj -nologo --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts=
```

```bash
dotnet test B4U.Tests/B4U.Tests.csproj -nologo --no-restore -m:1 --disable-build-servers -p:UsedAvaloniaProducts=
```

If you are diagnosing hangs:

```powershell
dotnet test B4U.Tests\B4U.Tests.csproj --blame-hang-timeout 60s
```

```bash
dotnet test B4U.Tests/B4U.Tests.csproj --blame-hang-timeout 60s
```

## Best Practices

- Keep ViewModels UI-framework agnostic, but acknowledge that some grid-backed construction paths are dispatcher-bound in Avalonia 12.
- Prefer focused tests over broad shell-level tests.
- Do not use plain `[Fact]` for `TreeDataGrid`-backed tests just because it "seems to pass" on one machine.
- When test-only hooks are added to production code, annotate them with a comment explaining the test need.
- Keep functional/live-Perforce validation separate from routine local verification.
