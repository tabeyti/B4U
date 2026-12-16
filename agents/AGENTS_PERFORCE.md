# B4U Agent Guide: Perforce Integration

Load this file when work touches Perforce, P4 commands, file-state operations, native progress callbacks, or `B4U.Perforce`.

## Core rules

- All P4 operations go through `PerforceService`, which is a DI singleton.
- Never shell out to P4 from ViewModels or duplicate P4 logic outside the service layer.
- Wrap P4 operations with `IsLoading` and `try/finally`.
- Route file-state operations such as edit, revert, shelve, unshelve, and reopen through `CommandRelayManager`.
- For long-running P4 operations, first check whether the native progress callback path can be reused before inventing another progress mechanism.

## Adding a P4 API call

1. Read the existing methods in `PerforceServiceExtensions.cs` to understand the current pattern.
2. Use `src/B4U.Perforce/PerforceService.cs` for the base `RunXYZ` calls.
3. Create a response record in `src/B4U.Perforce/Records`.
4. Add the new extension method in `PerforceServiceExtensions.cs`.
5. If the P4 command returns one object, such as `p4 info`, return a single record.
6. If the P4 command returns multiple objects, return `IReadOnlyList<T>` where `T` is the record type.
7. If the P4 command takes multiple arguments, the API method should take the same arguments.
