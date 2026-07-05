# Adding a Perforce API Call

This guide walks through adding a new Perforce command to B4U.

## Overview

All P4 operations go through `PerforceService`. Commands are implemented as extension methods in `B4U.Perforce/Extensions/PerforceServiceExtensions.*.cs`.

`PerforceService` is a facade over an internal executor pipeline. Extension methods should stay focused on arguments, domain mapping, and result handling, not transport internals. Prefer record-based execution for tagged JSON commands so native execution can pass `JsonElement` records directly without serializing back to JSON-lines text.

The native bridge source of truth lives in the repo-root `native/` folder. `B4U.Perforce` links to the native source and build artifacts from there instead of maintaining a second copy under the managed project.

For the current native transport concurrency model and the remediation plan for true parallel request execution, see [Perforce Native Concurrency](../design/perforce-native-concurrency.md).

## Step-by-Step

### 1. Create a Record for the Response

Create a record in `B4U.Perforce/Records/`:

```csharp
namespace B4U.Perforce.Records;

public record YourRecord(
    string Field1,
    int Field2,
    DateTime? OptionalField
);
```

### 2. Add the Extension Method

Add to the appropriate `PerforceServiceExtensions.*.cs` file, or create a new one:

```csharp
// In PerforceServiceExtensions.YourCategory.cs

public static async Task<IReadOnlyList<YourRecord>> YourCommandAsync(
    this PerforceService service,
    string arg1,
    bool optionalFlag = false,
    CancellationToken cancellationToken = default)
{
    List<string> args = new() { "-ztag" };
    
    if (optionalFlag)
        args.Add("-f");
    
    args.Add(arg1);
    
    IReadOnlyList<JsonElement> records = await service.RunRecordsAsync(
        "yourcommand",
        args,
        cancellationToken).ConfigureAwait(false);
    
    return PerforceJsonRecordParser.ParseRecords<YourRecord>(
        records,
        service.SerializerOptions,
        service.Logger,
        nameof(YourCommandAsync));
}

```

Do not add command-local text splitting for normal tagged output. Use `RunRecordsAsync` plus `PerforceJsonRecordParser` unless the command is genuinely raw text, such as a diff/spec body that has a dedicated parser.

### 3. Use from ViewModels

```csharp
public class SomeViewModel : ViewModelBase
{
    private readonly PerforceService _perforceService;
    
    [ReactiveCommand]
    private async Task LoadDataAsync()
    {
        IsLoading = true;
        try
        {
            IReadOnlyList<YourRecord> records = await _perforceService.YourCommandAsync("//depot/...");
            Items = records;
        }
        finally
        {
            IsLoading = false;
        }
    }
}
```

## Patterns

### Single vs Multiple Results

```csharp
// Multiple results (most commands)
public static async Task<IReadOnlyList<YourRecord>> YourCommandAsync(...)

// Single result (e.g., p4 info)
public static async Task<YourRecord?> YourCommandAsync(...)
```

### Multiple Arguments

```csharp
public static async Task<IReadOnlyList<FStatRecord>> FstatAsync(
    this PerforceService service,
    IReadOnlyList<string> paths,  // Multiple paths
    CancellationToken cancellationToken = default)
{
    var args = new List<string> { "fstat", "-ztag" };
    args.AddRange(paths);
    // ...
}
```

### Error Handling

```csharp
public static async Task<PerforceOperationOutcome> YourMutatingCommandAsync(...)
{
    try
    {
        string? output = await service.RunAsync("yourcommand", args.ToArray()).ConfigureAwait(false);
        return PerforceOperationOutcome.Success(output);
    }
    catch (PerforceException ex)
    {
        return PerforceOperationOutcome.Failure(ex.Message);
    }
}
```

### Execution Pipeline (Important)

Do not duplicate command transport plumbing in extension methods.

- Use existing `PerforceService` methods (`RunRecordsAsync`, `RunAsync`, `RunRawAsync`, `RunWithInputAsync`, etc.).
- Let internal executors/decorators handle telemetry, auth retry, cancellation wiring, and transport selection.
- If transport behavior must change, update executor layer classes under `B4U.Perforce/Execution/` instead of adding one-off logic in extension methods.
- If an extension method accepts a `CancellationToken`, pass it through to `RunRecordsAsync(command, args, cancellationToken)` for tagged JSON commands. Do not catch and suppress `OperationCanceledException`; cancellation must reach the caller so command-log cancellation and refresh cancellation can stop long-running native requests.

### Tagged JSON Parsing Helper

For tagged JSON command output, prefer the shared parser helper instead of per-method `Split('\n')` loops. New command extensions should prefer the `IReadOnlyList<JsonElement>` overload with `RunRecordsAsync`:

```csharp
IReadOnlyList<JsonElement> records = await service.RunRecordsAsync(
    "yourcommand",
    args,
    cancellationToken).ConfigureAwait(false);

IReadOnlyList<YourRecord> typedRecords = PerforceJsonRecordParser.ParseRecords<YourRecord>(
    records,
    service.SerializerOptions,
    service.Logger,
    nameof(YourCommandAsync));
```

Use the string overload only for legacy helpers that still receive JSON-lines text:

```csharp
using B4U.Perforce.Parsing;

IReadOnlyList<YourRecord> records = PerforceJsonRecordParser.ParseRecords<YourRecord>(
    output,
    service.SerializerOptions,
    service.Logger,
    nameof(YourCommandAsync));
```

Use `PerforceJsonRecordParser.ParseSingle<T>(...)` for single-record commands, and `EnumerateNonEmptyLines(...)` when you need custom per-line handling.

If you need selective parsing, pass a `filter` predicate that inspects `JsonElement` before deserialization.

Native commands now default to structured record output for this path. `RunAsync` remains available for compatibility with helpers that still work with JSON-lines text, but it should not be the first choice for new tagged JSON APIs.

For diff and annotate-style parsing, use `PerforceDiffParser` in `B4U.Perforce/Parsing/PerforceDiffParser.cs` instead of adding parsing helpers to `PerforceService`.

### Native Pool Internals (For Maintainers)

If you need to add or modify low-level native pool invocation behavior:

- Prefer extending shared invocation plumbing in `B4U.Perforce/Native/PerforceConnection.cs`.
- Keep argv allocation/free, callback registration, and request-id tracking in shared helpers.
- Avoid introducing a new unmanaged invocation skeleton in a single method.

Current shared helpers:

- `NativeArgumentArray`
- `NativeCallbackRegistration`
- `NativeRequestRegistration`
- `InvokePooledCommand(...)`

### Native Progress Mapping (Priority 6)

Sync and submit native transfer accounting now shares one internal implementation in `B4U.Perforce/Progress/NativeTransferProgressMapper.cs`.

- Keep phase classification operation-specific.
- Reuse shared transfer keying and byte/file completion rollups through `NativeTransferProgressMapper`.

Reconcile and status-preview APIs now live in `PerforceServiceExtensions.Reconcile.cs` (not `PerforceServiceExtensions.Admin.cs`).

### Cancellation Safety Rules (Native + Managed)

When working in cancellation-sensitive paths, preserve the current callback lifetime guarantees:

- Native callback sink must stop accepting callbacks and wait for in-flight callbacks before teardown.
- Managed callback resolution must tolerate late/invalid callback handles.
- Never finalize/discard a native `ClientApi` connection before command callback objects are fully torn down.

## Existing Extension Files

| File | Commands |
| --- | --- |
| `PerforceServiceExtensions.Auth.cs` | login, logout, tickets |
| `PerforceServiceExtensions.Changes.cs` | changes, describe, submit |
| `PerforceServiceExtensions.Depot.cs` | dirs, files, fstat |
| `PerforceServiceExtensions.Edit.cs` | edit, add, delete, revert |
| `PerforceServiceExtensions.Shelve.cs` | shelve, unshelve |
| `PerforceServiceExtensions.Sync.cs` | sync, have |
| `PerforceServiceExtensions.Users.cs` | users, user |

## Checklist

- [ ] Record created in `Records/`
- [ ] Extension method in appropriate `PerforceServiceExtensions.*.cs`
- [ ] Uses `-ztag` for parseable output
- [ ] Returns `IReadOnlyList<T>` or single record
- [ ] Supports `CancellationToken`
- [ ] Wrapped with `IsLoading` in ViewModel
