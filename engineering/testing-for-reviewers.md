# Testing For Reviewers

B4U has several validation levels. The important distinction is between safe local checks and live infrastructure checks.

## Safe Checks

These checks should not require a live Perforce or Swarm server:

```powershell
.\scripts\b4u.ps1 -Task Build -Project App
.\scripts\b4u.ps1 -Task Build -Project Tests
.\scripts\b4u.ps1 -Task Test
```

The default test command excludes tests tagged with `Category=Functional`.

## What The Fast Suite Covers

The non-functional suite includes:

- parser and record mapping tests,
- ViewModel tests,
- workflow service tests,
- command planning tests,
- Avalonia Headless tests for UI-dependent behavior,
- progress accumulator and command telemetry tests.

These tests are meant to prove deterministic behavior without requiring a Perforce server.

## Functional Tests

Functional tests require live infrastructure and explicit setup. They exercise behavior that cannot be trusted through mocks alone:

- authentication and ticket recovery,
- workspace info and path mapping,
- pending changes,
- shelving and unshelving,
- submit,
- sync and progress callbacks,
- reconcile,
- resolve,
- diff/history,
- Swarm reviews and comments.

Functional test classes are tagged with:

```csharp
[Trait("Category", "Functional")]
```

Run them only when a seeded Perforce or Swarm environment is available:

```powershell
.\scripts\b4u.ps1 -Task Test -Filter "Category=Functional"
```

## Seeded Data

`B4U.Seeding` exists to create repeatable Perforce test data. That keeps functional tests from depending on a developer's personal workspace state.

The intended flow is:

```powershell
dotnet run --project src/B4U.Seeding -- seed --config src\B4U.Seeding\seedsettings.sample.json --profile smoke
dotnet run --project src/B4U.Seeding -- verify --config src\B4U.Seeding\seedsettings.sample.json
.\scripts\b4u.ps1 -Task Test -Filter "Category=Functional"
```

Use a real local `seedsettings.json` for private credentials. Do not commit that file.

## Diagnostic Capture And Replay

B4U can capture Perforce and Swarm service-boundary traffic for debugging. Captures are useful because bugs often depend on exact server payloads.

Treat captures as sensitive data. They can include project paths, users, changelists, review content, and server responses.

## Reviewer Guidance

Most reviewers should run the safe checks only. The functional suite is evidence of validation depth, but it is not a casual first-run requirement.

