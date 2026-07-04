# Runtime Connection Switching Plan

**Date**: 2026-05-29  
**Status**: Planning  
**Related**: `B4U/Views/HeaderStatusView.axaml`, `B4U/ViewModels/HeaderStatusViewModel.cs`, `B4U/Services/ConnectionManager.cs`, `B4U/Services/Lifecycle/ConnectionSessionCoordinator.cs`, `B4U/Services/PerforceAuthenticationService.cs`, `B4U/Services/Tools/SwarmConfigurationResolver.cs`, `B4U/Services/Tools/SwarmService.cs`

## Summary

Runtime switching is feasible, but it should be implemented as a connection-session feature rather than a header-only UI change. The current application already supports switching a saved full connection tuple through `ConnectionManager.SwitchToConnectionAsync(...)` and switching only the workspace through `ConnectionManager.SwitchWorkspaceAsync(...)`. The missing part is a safe, explicit session transition API for switching individual connection pieces, especially user and server, without leaving Perforce, Swarm, cached tool state, or open Code Review documents using stale identity.

The target experience is:

- Header shows `User`, `Client`, and `Server` as copyable field controls that can also open a subtle `ComboBox` picker.
- The controls visually match the existing `SelectableTextBlock` spacing and typography.
- `Client` can switch to another valid workspace for the active server/user.
- `User` can switch to another known user only after Perforce authentication succeeds for a compatible workspace.
- `Server` can switch between saved server/port entries and resolves a valid user/client pair.
- Any successful identity change clears or refreshes connection-scoped state and forces Swarm configuration to re-resolve.
- Any failed identity change rolls back `PerforceService` and leaves the previous session active.

## Current State

### Header UI

`B4U/Views/HeaderStatusView.axaml` currently renders the connection fields as `SelectableTextBlock` controls:

- `ConnManager.ActiveConnection.User`
- `ConnManager.ActiveConnection.Client`
- `ConnManager.ActiveConnection.Port`

It also has a separate chevron button that opens a `MenuFlyout` of `ConnManager.AvailableConnections` and calls `HeaderStatusViewModel.SwitchConnectionCommand`.

This means the current UX can switch only a saved full tuple. It cannot switch one field inline.

### Connection Manager

`B4U/Services/ConnectionManager.cs` owns:

- `ActiveConnection`
- `AvailableConnections`
- persisted `UserSettings.Connections`
- persisted `UserSettings.ActiveConnectionKey`
- mutation of `PerforceService.Port`, `PerforceService.User`, `PerforceService.Client`, and `PerforceService.Password`

Existing switching paths:

- `SwitchToConnectionAsync(ConnectionInfo connection)` tests a full connection, sets `PerforceService`, runs `EnsureAuthenticatedAsync()`, updates `ActiveConnection`, resets depot path to `/`, and persists settings.
- `SwitchWorkspaceAsync(string workspaceName)` updates only `PerforceService.Client` and `ActiveConnection.Client`, persists settings, updates user info, and relies on `ConnectionSessionCoordinator.WorkspaceSwitchRequested` for downstream refresh.

Important gap: `SwitchWorkspaceAsync` mutates state before a full workspace validation/authentication preflight. That is acceptable for the existing Workspaces tool flow, but the header should use a more robust transition API before exposing user/client/server mutation as lightweight controls.

### Session Reset

`B4U/Services/Lifecycle/ConnectionSessionCoordinator.cs` listens to:

- `ConnectionManager.ActiveConnection` changes
- `WorkspacesToolViewModel.WorkspaceSwitchRequested`

It clears shared state, resets History/Search/Pending/Users/Streams/Labels/Workspaces, clears Command Log, resets Swarm service configuration, and resets connection-scoped dock tools through `DockFactory.ResetConnectionScopedTools()`.

Important gap: workspace switching has a separate reset path, but user/server/client switching should all flow through one session transition result so every affected tool sees the correct reset level.

### Authentication

`B4U/Services/PerforceAuthenticationService.cs` registers `PerforceService.LoginRequestCallback`.

When Perforce auth fails:

- it prompts for a password,
- calls `PerforceService.LoginAsync(password)`,
- attempts `GetHostUnlockedLoginTicketAsync(password)` for Swarm,
- writes the Swarm ticket into `AppSettings.SwarmSettings` and `UserSettings.SwarmSettings`,
- clears the saved Perforce password from the active connection.

Current guardrail: explicit password login now short-circuits when `p4 login` returns no records, instead of immediately running `p4 login -s`. This prevents a wrong password entered during connection switching from recursively triggering the authentication callback and leaving the switch flow waiting on nested prompts.

Important gap: this writes a single global `UserSettings.SwarmSettings.Username/Ticket`. If the runtime user changes, a stale Swarm ticket for the previous user can be reused until config reset or reauth corrects it. The implementation needs an explicit Swarm auth invalidation/reauth path on user changes.

### Swarm Configuration

`B4U/Services/Tools/SwarmConfigurationResolver.cs` resolves:

- current connection key from `PerforceService.Port|User|Client`,
- Swarm URL from Perforce properties through `GetSwarmUrlAsync()`,
- Swarm auth user from `PerforceService.User`, then user settings, then app settings,
- Swarm ticket from user settings, app settings, `p4 login -ap`, or local ticket file.

`SwarmService.ResetForConnectionChangeAsync()` resets the resolver and clears review status cache.

Important gap: resolver cache reset is already correct, but user-scoped ticket storage is not connection-keyed. For safe runtime user switching, persisted Swarm credentials should not be a single global ticket.

## Feasibility

Feasible with medium complexity.

The low-risk portion is replacing the header fields with a custom ComboBox-like field control and using existing full-connection switching. The higher-risk portion is making `User`, `Client`, and `Server` independently switchable because the valid values are interdependent:

| Field | Feasibility | Notes |
|-------|-------------|-------|
| Client | High | Existing `SwitchWorkspaceAsync` and `WorkspacesAsync(user)` already cover most of this. Needs validation and rollback. |
| User | Medium | User list exists through `UsersAsync()`, but switching user requires auth, a valid client, and Swarm ticket invalidation. |
| Server | Medium | Use saved connections as the source of server choices. Do not try to auto-discover arbitrary servers. Server switch must choose or prompt for user/client. |
| Full connection | High | Already supported by `SwitchToConnectionAsync`. New UI can reuse this for safe first milestone. |
| Swarm reauth | Medium-high | Current ticket storage is global. Needs connection/user-scoped ticket handling or deliberate ticket invalidation on identity changes. |

## Non-Goals

- Do not shell out to `p4` from ViewModels.
- Do not add reflection-based control or binding behavior.
- Do not make arbitrary server discovery part of the first implementation.
- Do not keep open Code Review documents alive across identity changes unless they are explicitly marked stale and reloaded under the new identity.
- Do not silently switch to a user/client tuple that has not passed Perforce auth.

## Target Architecture

### Session Mutation Model

Add explicit request and result models under `B4U/Models/Connections/`:

```csharp
public enum ConnectionSwitchKind
{
    FullConnection,
    Server,
    User,
    Client
}

public sealed record ConnectionSwitchRequest
{
    public ConnectionSwitchKind Kind { get; init; }
    public string? Port { get; init; }
    public string? User { get; init; }
    public string? Client { get; init; }
    public ConnectionInfo? ExistingConnection { get; init; }
}

public sealed record ConnectionSwitchResult
{
    public bool Success { get; init; }
    public string? ErrorMessage { get; init; }
    public ConnectionInfo? PreviousConnection { get; init; }
    public ConnectionInfo? ActiveConnection { get; init; }
    public bool UserChanged { get; init; }
    public bool ClientChanged { get; init; }
    public bool PortChanged { get; init; }
}
```

The exact shape can change, but the key rule is that the switch path returns what changed. `ConnectionSessionCoordinator` can then choose the right reset scope without duplicating comparison logic.

### Connection Manager API

Extend `ConnectionManager` with one public switch method:

```csharp
public Task<ConnectionSwitchResult> SwitchConnectionPartAsync(ConnectionSwitchRequest request);
```

This method should:

1. Acquire the existing `_connectionLock`.
2. Snapshot the current `PerforceService` values and active connection fields.
3. Resolve the candidate tuple.
4. Validate the candidate tuple with a connection test or targeted Perforce command.
5. Apply the candidate tuple to `PerforceService`.
6. Run `EnsureAuthenticatedAsync()` and allow the existing login callback to prompt if needed.
7. If auth succeeds, update `ActiveConnection`, `AvailableConnections`, active flags, and settings.
8. If auth fails, restore the previous `PerforceService` values and leave `ActiveConnection` unchanged.
9. Return a result that says which parts changed.

Keep `SwitchToConnectionAsync(...)` and `SwitchWorkspaceAsync(...)` as compatibility wrappers that call the new method. This preserves existing callers while preventing future switch paths from drifting.

### Candidate Resolution Rules

Use deterministic rules so a smaller model can implement this without guessing.

| Request kind | Candidate resolution |
|--------------|----------------------|
| `FullConnection` | Use the provided `ExistingConnection`. This is current behavior. |
| `Client` | Keep active port/user. Replace client. Require `clients -u <user>` contains the selected client or `client -o <client>` succeeds and owner/permissions are acceptable. |
| `User` | Keep active port. Prefer current client only if it is valid for the new user. Otherwise choose the most recent saved connection matching port/user, then first workspace from `WorkspacesAsync(newUser)`. |
| `Server` | Use saved connections whose `Port` matches the selected server. Prefer same user/client if present, then same user, then first saved tuple for that server. |

If resolution cannot produce a valid tuple, do not mutate state. Notify the user with an actionable message.

### Connection Options Provider

Add a small service under `B4U/Services/Base/IConnectionOptionProvider.cs`:

```csharp
public interface IConnectionOptionProvider
{
    Task<IReadOnlyList<ConnectionFieldOption>> GetServerOptionsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ConnectionFieldOption>> GetUserOptionsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ConnectionFieldOption>> GetClientOptionsAsync(CancellationToken cancellationToken = default);
}
```

Implementation: `B4U/Services/ConnectionOptionProvider.cs`.

Option sources:

- Server options: distinct saved `UserSettings.Connections.Port` values.
- User options: distinct saved users for active port first; optionally enrich from `PerforceService.UsersAsync()` when authenticated.
- Client options: `PerforceService.WorkspacesAsync(activeUser)` with saved matching connections pinned at top.

`ConnectionFieldOption` should include:

- `Kind`
- `Value`
- `DisplayText`
- `SubText`
- `IsCurrent`
- `IsSaved`
- `IsCompatible`

Do not make the header ViewModel query Perforce directly. Header ViewModel should call this provider and `ConnectionManager`.

## Header Control Plan

### Control Name

Add a custom control:

- `B4U/Controls/SwitchableConnectionField.axaml`
- `B4U/Controls/SwitchableConnectionField.axaml.cs`

Purpose: a compact, selectable-text-like field that opens a ComboBox/Flyout picker.

### Behavior

The control should:

- display a value with the same baseline and margins as `SelectableTextBlock`,
- allow copying the current value,
- show a small chevron only when options are available,
- open a `ComboBox`-style popup with options,
- expose a command when an item is selected,
- stay visually subtle in the header.

Do not put switching logic in the control. It should expose bindable properties:

```csharp
public string? Label { get; set; }
public string? Value { get; set; }
public IEnumerable? ItemsSource { get; set; }
public object? SelectedItem { get; set; }
public ICommand? SelectionCommand { get; set; }
public bool IsLoading { get; set; }
```

Use `StyledProperty` only for style-facing properties. Prefer `DirectProperty` for internal state if needed.

### Styling

Add a control style file:

- `B4U/Styles/Controls/SwitchableConnectionField.axaml`

Merge it after Semi resources in `B4U/App.axaml`.

The inner picker should use `Classes="Bordered"` as requested. Style changes should be scoped to this control, not global `ComboBox`, for example:

```xml
<Style Selector="ComboBox.ConnectionFieldPicker.Bordered">
    <Setter Property="Padding" Value="{DynamicResource AppVar.Thickness.ExtraTight}" />
</Style>
```

If a half-size chevron requires template access, create a local `ControlTheme` for `ComboBox` under `B4U/Styles/Controls/SwitchableConnectionField.axaml` rather than changing all Semi ComboBoxes.

Use app-owned resources:

- icons: `{DynamicResource AppIcon.ChevronDown}`
- brushes: `AppBrush.*`
- spacing/font sizes: `AppVar.*`

Avoid raw `Semi*` resources in feature XAML. Style override files may reference provider internals only when needed.

### Header XAML Replacement

Replace each field row in `HeaderStatusView.axaml` with:

- `TextBlock` label remains passive.
- `SwitchableConnectionField` value replaces `SelectableTextBlock`.

Initial order:

1. Implement `Client` switching first.
2. Add `User` picker after auth and Swarm reauth are safe.
3. Add `Server` picker after candidate tuple resolution is implemented.

Keep the existing full-connection dropdown until all three fields are stable. Removing it should be a final cleanup, not part of the first milestone.

## Swarm Reauthentication Plan

### Problem

The current Swarm ticket override is stored globally in `UserSettings.SwarmSettings.Ticket`. Runtime user switching can accidentally reuse a ticket created for a previous user if the resolver sees a non-empty override before trying to create or read a ticket for the new user.

### Required Change

Replace single-ticket user settings with connection-scoped ticket storage.

Add to `SwarmSettings` or a new `SwarmCredentialSettings` model:

```csharp
public Dictionary<string, SwarmCredentialOverride> CredentialOverrides { get; set; } = new();

public sealed class SwarmCredentialOverride
{
    public string? Username { get; set; }
    public string? Ticket { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }
}
```

Key format:

```text
<port>|<user>
```

Do not include client in the Swarm credential key unless a server requires client-specific auth. Perforce tickets are generally server/user scoped.

Migration behavior:

- If existing `UserSettings.SwarmSettings.Username/Ticket` exists, treat it as a legacy fallback only when it matches current `PerforceService.User`.
- On successful password auth, write the host-unlocked ticket to the scoped credential key.
- On user or server switch, force `SwarmConfigurationResolver.ResetAsync()` before any Code Review call.
- If no scoped ticket exists for the new user, try `GetHostUnlockedLoginTicketAsync()` and `GetLoginTicketAsync()`.
- If Swarm returns `401` or `403`, clear the scoped credential key and prompt through the same Perforce authentication path if possible.

### API Changes

Add to `ISwarmConfigurationResolver`:

```csharp
Task InvalidateCredentialsAsync(string? port, string? user);
```

Add to `ISwarmService`:

```csharp
Task ResetForIdentityChangeAsync(bool credentialsMayHaveChanged);
```

`ResetForConnectionChangeAsync()` can delegate to this new method.

### Code Review Safety

On identity change:

- Close or reset open Code Review documents through `DockFactory.ResetConnectionScopedTools()`.
- Reload the listing document under the new user only after Swarm config resolves.
- Any in-flight Code Review requests must be versioned or cancelled so stale responses cannot populate the UI after a switch.

## Implementation Milestones

### Milestone 0: Characterization

Goal: lock down existing behavior before changing runtime switching.

Tasks:

- Add tests for `ConnectionManager.SwitchToConnectionAsync(...)` success and rollback behavior using a fake Perforce service or seam.
- Add tests for `SwitchWorkspaceAsync(...)` current behavior.
- Add tests for `SwarmConfigurationResolver` choosing user settings ticket, app settings ticket, host-unlocked ticket, and p4 ticket fallback.
- Add one UI smoke test or view compilation test for `HeaderStatusView.axaml`.

Acceptance:

- Existing full connection switching still works.
- Workspace switching still updates active client and saved settings.
- Swarm resolver behavior is documented in tests before changing it.

### Milestone 1: Session Switch API

Goal: centralize all connection tuple mutation.

Tasks:

- Add `ConnectionSwitchKind`, `ConnectionSwitchRequest`, and `ConnectionSwitchResult`.
- Implement `ConnectionManager.SwitchConnectionPartAsync(...)`.
- Refactor `SwitchToConnectionAsync(...)` to call the new API.
- Refactor `SwitchWorkspaceAsync(...)` to call the new API.
- Preserve `UpdateActiveConnectionFlags()` and `SaveConnectionsToSettings()` behavior.
- Ensure rollback restores `PerforceService.Port/User/Client/Password` and leaves `ActiveConnection` unchanged.

Acceptance:

- Full connection switch behavior is unchanged.
- Client switch has validation and rollback.
- Failed auth does not mutate persisted settings.
- The result object identifies port/user/client changes.

### Milestone 2: Unified Session Coordination

Goal: make all identity changes reset the correct tool state.

Tasks:

- Add a `ConnectionChanged` event or observable result stream on `ConnectionManager`.
- Update `ConnectionSessionCoordinator` to consume the switch result instead of independently comparing only `ActiveConnection`.
- Use one reset path for full, server, user, and client changes.
- Keep workspace-only refresh behavior if it should remain lighter than full identity reset.
- Add cancellation/version guards for refresh tasks started by connection changes.

Acceptance:

- Full connection switch resets Pending, Nav, Users, Streams, Labels, Workspaces, History, Search, Command Log, Swarm, Diff, Blame, Change Details, and Code Review.
- Client-only switch resets workspace-sensitive state and refreshes dependent tools.
- Multiple rapid switches cannot apply stale refresh results out of order.

### Milestone 3: Swarm Credential Scoping

Goal: prevent stale Swarm identity after user/server changes.

Tasks:

- Add connection/user-scoped Swarm credential storage.
- Migrate legacy single-ticket settings as a fallback only when username matches.
- Update `PerforceAuthenticationService` to write scoped host-unlocked tickets.
- Update `SwarmConfigurationResolver` to read scoped credentials before legacy credentials.
- Add `InvalidateCredentialsAsync(...)` and clear scoped credentials on Swarm auth failure.
- Ensure `SwarmService.ResetForConnectionChangeAsync()` clears resolver and caches.

Acceptance:

- Switching from user A to user B cannot reuse user A's Swarm ticket.
- Successful Perforce reauth can refresh the Swarm ticket for the new user.
- Code Review listing reloads using the new user identity.
- Swarm review status cache is cleared after identity change.

### Milestone 4: Connection Options Provider

Goal: provide header pickers with safe option lists.

Tasks:

- Add `IConnectionOptionProvider` and implementation.
- Server options come from saved connections.
- User options come from saved connections for active port and optionally `UsersAsync()`.
- Client options come from `WorkspacesAsync(activeUser)`.
- Cache option lists per connection key with short expiration.
- Clear option cache on connection switch.

Acceptance:

- Header ViewModel can request options without knowing Perforce command details.
- Client list is limited to the active user where possible.
- Server list does not invent unknown servers.
- Option loading failure leaves current field usable and reports a notification.

### Milestone 5: Switchable Field Control

Goal: build the reusable UI primitive.

Tasks:

- Add `SwitchableConnectionField` control and style.
- Add `B4U/Styles/Controls/SwitchableConnectionField.axaml`.
- Merge the style in `B4U/App.axaml`.
- Use `Classes="Bordered"` on the picker surface.
- Scope reduced padding and half-size chevron styling to this control.
- Preserve selectable/copy behavior through a context menu or selectable text presenter.

Acceptance:

- Control compiles with explicit `x:DataType` where templates need bindings.
- Header field spacing matches existing `SelectableTextBlock` rows.
- Chevron is visually smaller only in this field control.
- No global ComboBox padding regression.

### Milestone 6: Header Integration

Goal: expose runtime switching from the header.

Tasks:

- Add option collections and loading state to `HeaderStatusViewModel`.
- Add commands: `SwitchServerCommand`, `SwitchUserCommand`, `SwitchClientCommand`.
- Replace the three `SelectableTextBlock` fields in `HeaderStatusView.axaml` with `SwitchableConnectionField`.
- Keep the existing full connection dropdown as a fallback.
- Show warnings when switching is blocked by missing auth, missing workspace, or invalid tuple.

Acceptance:

- Client can be switched from the header.
- User switch prompts for auth when required.
- Server switch selects a valid saved tuple or fails without mutation.
- Avatar reloads for the new active user.
- Manual refresh still works after switching.

### Milestone 7: Cleanup And Documentation

Goal: make the feature maintainable after it ships.

Tasks:

- Update `docs/src/content/docs/features/authentication.md`.
- Update `docs/src/content/docs/features/swarm.md`.
- Update `docs/src/content/docs/troubleshooting/perforce-connection.md`.
- Add a short section to the appropriate header/top-bar feature documentation if one exists.
- Decide whether to remove the old full-connection dropdown after field pickers prove stable.

Acceptance:

- Docs describe runtime switching, auth prompts, and Swarm ticket behavior.
- Troubleshooting docs explain how to recover from failed user/client/server switches.
- No implementation notes are left only in PR text.

## Test Plan

### Unit Tests

- `ConnectionManager` full switch success.
- `ConnectionManager` full switch auth failure rollback.
- `ConnectionManager` client switch success.
- `ConnectionManager` client switch invalid workspace rollback.
- `ConnectionManager` user switch chooses compatible workspace.
- `ConnectionManager` server switch chooses saved tuple deterministically.
- `ConnectionSessionCoordinator` runs full reset for user/server changes.
- `ConnectionSessionCoordinator` runs workspace reset for client-only changes.
- `SwarmConfigurationResolver` does not reuse a legacy/global ticket for a different user.
- `SwarmConfigurationResolver` reads scoped ticket for current port/user.
- `PerforceAuthenticationService` writes scoped Swarm ticket after successful login.

### ViewModel Tests

- Header option loading populates user/client/server options.
- Selecting the current option is a no-op.
- Failed switch shows warning and leaves field values unchanged.
- Successful switch updates field values and reloads avatar.
- Rapid consecutive switches ignore stale option-loading results.

### UI Tests

- `HeaderStatusView.axaml` compiles with the new control.
- `SwitchableConnectionField` template loads.
- Header compact and normal modes both render without binding errors.
- ComboBox popup uses `Bordered` class and scoped compact styling.

### Manual Tests

- Switch client under the same user and verify Pending/Nav/History/Search reset correctly.
- Switch to another saved connection on the same server.
- Switch to another user with no valid ticket and verify password prompt.
- Switch to another user, open Code Review, and verify "My Reviews" reflects the new user.
- Switch back to the original user and verify Swarm does not use the wrong ticket.
- Try a failed password prompt and verify previous connection remains active.
- Try a server switch where no compatible workspace exists and verify no mutation occurs.

## Implementation Checklist

- Start with tests and the session switch API. Do not start with XAML.
- Keep all Perforce operations in services or `B4U.Perforce` extensions.
- Keep the header ViewModel as orchestration only.
- Make every switch transactional: snapshot, validate, apply, authenticate, commit, or rollback.
- Treat user and server changes as identity changes for Swarm.
- Do not persist new active connection settings until auth succeeds.
- Use app-owned `AppIcon`, `AppBrush`, and `AppVar` resources in feature XAML.
- Scope ComboBox padding and chevron changes to the new control.
- Keep the old full-connection dropdown until the new field pickers are proven stable.
