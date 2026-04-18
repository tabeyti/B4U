# Refresh

Coordinates application refresh behavior for Perforce-backed tools.

The feature has two entry points:
- Auto-refresh from `AutoRefreshService`
- Manual global refresh from the header refresh button in `HeaderStatusView`

Both paths now route through the same coordinator so they stay behaviorally aligned.

## Auto-refresh

- Implemented by `AutoRefreshService`
- Triggered by the configured timer in `UserSettings.AutoRefresh`
- Executes the shared visible-tool refresh path through `IRefreshCoordinator.RefreshVisibleToolsAsync()`
- Refreshes the Pending tool on every pass
- Refreshes other tools only when they are currently visible/active:
  - Nav
  - History
  - Users
  - Workspaces
- Skips overlapping runs if a previous visible-tool refresh is still in progress

This keeps auto-refresh passive and close to P4Vâ€™s observed behavior: refresh what is already on-screen and avoid eagerly reloading hidden tools.

## Global (header) refresh

- Triggered by the refresh button in `B4U/Views/HeaderStatusView.axaml`
- Bound to `HeaderStatusViewModel.RefreshCommand`
- Uses the same `IRefreshCoordinator.RefreshVisibleToolsAsync()` path as auto-refresh
- Refreshes Pending unconditionally, then refreshes any currently visible tool with its own in-place refresh command
- Does not tear down tool state or rebuild the dock layout

## P4V parity notes

The captured P4V logs in `D:\temp\p4v-manual-auto-refresh-commands.txt` showed that manual and auto refresh were largely the same when Pending and Depot Nav were visible:
- Both refreshed pending changelists
- Both refreshed per-changelist opened status via `fstat -Rco`
- Both refreshed unresolved status via `fstat -Rcu`
- Both refreshed depot/navigation state lazily based on what was visible

The main practical differences in the capture were command ordering and one manual-path `opened -So` query. B4Unow mirrors that more closely by using `opened -So` for batched pending opened-status checks and by sharing a single visible-tool refresh path between manual and automatic refresh.

## Implementation

Primary types:
- `B4U/Services/Base/IRefreshCoordinator.cs`
- `B4U/Services/RefreshCoordinator.cs`
- `B4U/Services/AutoRefreshService.cs`
- `B4U/ViewModels/HeaderStatusViewModel.cs`
- `B4U/Views/HeaderStatusView.axaml`

Behavioral rules:
- Pending refresh remains the backbone of refresh because it updates the changelist list and selected changelist details
- Visible tools refresh in place using their existing tool-level refresh commands
- Hidden tools are left alone until they become visible again
- Overlapping global/auto refresh requests are coalesced by the coordinator
