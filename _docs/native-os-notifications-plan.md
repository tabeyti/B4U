# Native OS Notifications Integration Plan

Date: 2026-06-28

## Summary

B4U should add native operating-system notifications as an additional notification sink. They must not replace the existing in-app `INotificationService` overlay. The first supported platform is Windows toast notifications. macOS and Linux remain TBD behind the same abstraction.

The first useful cases are workflow-level events: sync complete, submit complete, reconcile complete, long-running operation complete, operation failure, authentication required, and selected review/update events. Do not emit native notifications for every low-level Perforce command.

This plan is intentionally implementation-oriented. Follow the file names and phase order unless the code has moved.

## Implementation Status

Status as of 2026-06-29:

- Added `B4U.NativeNotifications.Abstractions` for cross-platform notification request models and service contracts.
- Added `B4U.Platform.Windows` for the first Windows toast backend.
- Kept `B4U` targeting `net10.0`; Windows-specific code is isolated in the platform project.
- Added `NativeNotificationServiceLoader` to dynamically load optional platform assemblies and resolve their output-directory dependencies.
- Added `NativeNotificationSettings` under `UserSettings.NativeNotifications`.
- Added Settings > Notifications UI in `NotificationsSettingsPageView`.
- Extended `NotificationService` with `AppNotificationRequest` routing, category checks, delivery modes, duration threshold, and repeated-failure throttling.
- Added `IWindowActivityService` and a safe unsupported platform implementation.
- Added focused unit/headless coverage in `NotificationServiceTests` and `SettingsDialogViewModelTests`.

Current validation:

```powershell
.\scripts\b4u.ps1 -Task Build -Project App
.\scripts\b4u.ps1 -Task Test -Filter "FullyQualifiedName~NotificationServiceTests|FullyQualifiedName~SettingsDialogViewModelTests"
```

Known warning:

- `B4U.Platform.Windows` uses `CommunityToolkit.WinUI.Notifications` 7.1.2, which currently brings a transitive `System.Drawing.Common` 4.7.0 vulnerability warning.

Remaining follow-ups:

- Wire native-eligible workflow producers for sync completion, long-running operation completion, operation failure, authentication required, and selected review updates.
- Add native notification activation routing back into B4U surfaces.
- Decide macOS and Linux platform implementations.
- Revisit the Windows toast package if a maintained replacement becomes available.

## Current B4U Context

Relevant existing code:

- `B4U/Services/NotificationService.cs`
  - Current central in-app notification implementation.
  - Uses `Avalonia.Controls.Notifications.Notification` and `NotifyInteraction`.
- `B4U/Services/Base/INotificationService.cs`
  - Existing service interface used broadly by ViewModels and services.
- `B4U/Configuration/UserSettings.cs`
  - Persists user-owned settings in `usersettings.json`.
  - Already owns `SystemTray`, `NativeLogging`, `ContextMenus`, and other nested setting objects.
- `B4U/Views/Dialogs/SettingsDialogView.axaml`
  - Main settings shell.
  - Displays individual settings page controls through `settingsViews:*SettingsPageView`.
- `B4U/ViewModels/Dialogs/SettingsDialogViewModel.cs`
  - Owns settings page registration, selected-page state, staged settings values, change tracking, save/cancel behavior.
- `B4U/Services/TrayIconService.cs`
  - Existing tray integration and menu.
  - Useful for hidden-window state and notification click actions, but native notifications must not require tray to be enabled.
- `B4U/ViewModels/ProgressQueueViewModel.cs`
  - Tracks queued/active long-running operations.
- `B4U/Services/Workflows/*WorkflowService.cs`
  - Current home for workflow-level sync/submit/reconcile/undo/label operations.

Load these companion agent guides before implementing:

- `agents/AGENTS_CONFIGURATION_LOGGING.md`
- `agents/AGENTS_UI.md`
- `agents/AGENTS_DIALOGS.md`
- `agents/AGENTS_TESTING_BUILD.md`

## Reference Libraries

Use these repositories as groundwork, not as architecture:

- `loyvsc/DesktopNotificationsFixed`
  - README describes a cross-platform native toast library.
  - Windows support includes show, hide, schedule, launch actions, buttons, and images.
  - `WindowsApplicationContext` sets an AppUserModelID and creates a Start Menu shortcut for unpackaged Windows apps.
  - `WindowsNotificationManager` wraps Windows toast APIs and exposes activation/dismissal events.
- `MrDoe/DesktopNotificationsNet8`
  - Appears to be a .NET 8-oriented port of the same original library.
  - README still calls for macOS help, so do not treat it as maintained cross-platform coverage.

Decision:

- Do not wire B4U directly to either package as a permanent dependency in the first pass.
- Reuse concepts and small MIT-licensed implementation details only after license review and attribution.
- Keep all borrowed or adapted code behind B4U-owned interfaces so B4U can later switch to a maintained Windows notification stack.
- If code is copied, update `THIRD_PARTY_NOTICES.md` in the same PR.

Source links:

- `https://github.com/loyvsc/DesktopNotificationsFixed`
- `https://github.com/MrDoe/DesktopNotificationsNet8`
- `https://github.com/loyvsc/DesktopNotificationsFixed/blob/master/DesktopNotifications.Windows/WindowsApplicationContext.cs`
- `https://github.com/loyvsc/DesktopNotificationsFixed/blob/master/DesktopNotifications.Windows/WindowsNotificationManager.cs`

## Goals

- Add native OS notifications as a second sink behind existing app notification flow.
- Preserve all current in-app notification behavior by default.
- Support Windows first.
- Make unsupported platforms safe no-ops.
- Make notification routing configurable in Settings.
- Keep Views passive and ViewModels testable.
- Keep Windows-specific implementation isolated to infrastructure/services.
- Avoid notification spam by using explicit categories, minimum durations, and throttling.
- Avoid secrets and large path lists in notification text.

## Non-Goals

- Do not remove or replace `INotificationService.NotifyInteraction`.
- Do not add macOS or Linux implementations in the first PR.
- Do not make every existing `NotifySuccess/NotifyWarning/NotifyError` call produce a native notification.
- Do not show native notifications for every successful `p4` command.
- Do not store notification history.
- Do not require the system tray feature to be enabled before native notifications can work.
- Do not introduce reflection for platform routing.

## Recommended Defaults

Use conservative defaults:

```csharp
NativeNotifications.IsEnabled = false;
NativeNotifications.DeliveryMode = NativeNotificationDeliveryMode.WhenAppInactive;
NativeNotifications.MinimumOperationDurationSeconds = 10;
NativeNotifications.RepeatedFailureThrottleSeconds = 60;
NativeNotifications.ShowActionButtons = true;
NativeNotifications.Categories.SyncCompleted = true;
NativeNotifications.Categories.LongRunningOperationCompleted = true;
NativeNotifications.Categories.OperationFailed = true;
NativeNotifications.Categories.AuthenticationRequired = true;
NativeNotifications.Categories.ConnectionStatus = false;
NativeNotifications.Categories.ReviewUpdates = false;
```

Reasoning:

- Existing users should not suddenly receive OS notifications.
- Once enabled, native notifications should be useful when B4U is hidden or inactive.
- Completion notifications should be limited to long-running work.
- Failure/authentication notifications are higher value than routine success messages.

## Settings Model

Add:

`B4U/Configuration/NativeNotificationSettings.cs`

```csharp
namespace B4U.Configuration;

/// <summary>
/// User settings for native operating-system notifications.
/// </summary>
public sealed class NativeNotificationSettings
{
    public bool IsEnabled { get; set; }

    public NativeNotificationDeliveryMode DeliveryMode { get; set; } =
        NativeNotificationDeliveryMode.WhenAppInactive;

    public int MinimumOperationDurationSeconds { get; set; } = 10;

    public int RepeatedFailureThrottleSeconds { get; set; } = 60;

    public bool ShowActionButtons { get; set; } = true;

    public NativeNotificationCategorySettings Categories { get; set; } = new();

    public NativeNotificationSettings Clone() =>
        new()
        {
            IsEnabled = IsEnabled,
            DeliveryMode = DeliveryMode,
            MinimumOperationDurationSeconds = MinimumOperationDurationSeconds,
            RepeatedFailureThrottleSeconds = RepeatedFailureThrottleSeconds,
            ShowActionButtons = ShowActionButtons,
            Categories = Categories?.Clone() ?? new NativeNotificationCategorySettings()
        };
}

public enum NativeNotificationDeliveryMode
{
    WhenAppInactive,
    Always,
    WarningsAndErrorsOnly
}

public sealed class NativeNotificationCategorySettings
{
    public bool SyncCompleted { get; set; } = true;
    public bool LongRunningOperationCompleted { get; set; } = true;
    public bool OperationFailed { get; set; } = true;
    public bool AuthenticationRequired { get; set; } = true;
    public bool ConnectionStatus { get; set; }
    public bool ReviewUpdates { get; set; }

    public NativeNotificationCategorySettings Clone() =>
        new()
        {
            SyncCompleted = SyncCompleted,
            LongRunningOperationCompleted = LongRunningOperationCompleted,
            OperationFailed = OperationFailed,
            AuthenticationRequired = AuthenticationRequired,
            ConnectionStatus = ConnectionStatus,
            ReviewUpdates = ReviewUpdates
        };
}
```

Update:

`B4U/Configuration/UserSettings.cs`

- Add:

```csharp
/// <summary>
/// Settings for native operating-system notifications.
/// </summary>
public NativeNotificationSettings NativeNotifications { get; set; } = new();
```

- In the copy constructor, add:

```csharp
NativeNotifications = userSettings.NativeNotifications?.Clone() ?? new NativeNotificationSettings();
```

- Keep null handling because existing `usersettings.json` files will not have this object.

## Notification Models

Add:

`B4U.NativeNotifications.Abstractions/Models/AppNotificationRequest.cs`

```csharp
namespace B4U.Models.Notifications;

public sealed record AppNotificationRequest
{
    public required string Title { get; init; }
    public required string Message { get; init; }
    public AppNotificationSeverity Severity { get; init; }
    public AppNotificationCategory Category { get; init; } = AppNotificationCategory.General;
    public bool AllowNativeNotification { get; init; }
    public TimeSpan? OperationDuration { get; init; }
    public AppNotificationAction? Action { get; init; }
}

public enum AppNotificationSeverity
{
    Info,
    Success,
    Warning,
    Error
}

public enum AppNotificationCategory
{
    General,
    SyncCompleted,
    LongRunningOperationCompleted,
    OperationFailed,
    AuthenticationRequired,
    ConnectionStatus,
    ReviewUpdate
}

public sealed record AppNotificationAction
{
    public required AppNotificationActionKind Kind { get; init; }
    public string? Argument { get; init; }
}

public enum AppNotificationActionKind
{
    OpenB4U,
    OpenPending,
    OpenProgressDetails,
    OpenCommandLog,
    OpenConnectionManager,
    OpenCodeReview
}
```

Rules:

- Existing `NotifySuccess`, `NotifyInfo`, `NotifyWarning`, and `NotifyError` wrappers should keep working.
- Existing wrappers should default `AllowNativeNotification` to `false` to avoid accidental spam.
- New workflow-level producers should call a new typed method with `AllowNativeNotification = true`.

## Service Interfaces

Update:

`B4U/Services/Base/INotificationService.cs`

Add:

```csharp
Task NotifyAsync(AppNotificationRequest request);
```

Add:

`B4U.NativeNotifications.Abstractions/Services/INativeNotificationService.cs`

```csharp
using B4U.Models.Notifications;

namespace B4U.Services.Base;

/// <summary>
/// Sends native operating-system notifications when the current platform supports them.
/// </summary>
public interface INativeNotificationService : IDisposable
{
    bool IsAvailable { get; }
    string PlatformName { get; }
    string AvailabilityStatus { get; }
    Task InitializeAsync();
    Task ShowAsync(AppNotificationRequest request);
}
```

Add:

`B4U/Services/Base/IWindowActivityService.cs`

```csharp
namespace B4U.Services.Base;

/// <summary>
/// Reports whether B4U's main window is currently visible and active.
/// </summary>
public interface IWindowActivityService
{
    bool IsMainWindowVisible { get; }
    bool IsMainWindowActive { get; }
    bool IsAppInactive { get; }
}
```

Implementation note:

- `WindowActivityService` may use `IClassicDesktopStyleApplicationLifetime.MainWindow`.
- It should live in `B4U/Services/`.
- It is allowed to reference Avalonia desktop types.

## Service Implementation

Update:

`B4U/Services/NotificationService.cs`

Constructor should receive:

- `UserSettings`
- `INativeNotificationService`
- `IWindowActivityService`
- `Serilog.ILogger`

If constructor churn is too large, keep the parameterless constructor only for tests and add a primary constructor used by DI. Prefer updating tests with a reusable fake if the churn is manageable.

Flow:

1. `NotifySuccess/Info/Warning/Error` builds an `AppNotificationRequest`.
2. `NotifyAsync(AppNotificationRequest request)` logs as today.
3. It sends the existing Avalonia in-app notification through `NotifyInteraction`.
4. It evaluates native routing.
5. If routing allows, call `INativeNotificationService.ShowAsync(request)`.

Native routing rules:

- If `request.AllowNativeNotification` is false, do not route native.
- If `UserSettings.NativeNotifications.IsEnabled` is false, do not route native.
- If `INativeNotificationService.IsAvailable` is false, do not route native.
- If the category is disabled, do not route native.
- If `OperationDuration` is set and category is a completion category, require it to be at least `MinimumOperationDurationSeconds`.
- If delivery mode is `WhenAppInactive`, require `IWindowActivityService.IsAppInactive`.
- If delivery mode is `WarningsAndErrorsOnly`, allow warning/error always and allow success/info only when inactive.
- If delivery mode is `Always`, route enabled categories regardless of window state.
- Throttle repeated operation failures by category/title/message fingerprint for `RepeatedFailureThrottleSeconds`.

Add:

`B4U/Services/UnsupportedNativeNotificationService.cs`

Behavior:

- `IsAvailable = false`
- `PlatformName = OperatingSystem.IsWindows() ? "Windows" : "Unsupported"`
- `AvailabilityStatus` explains that native notifications are unavailable.
- `InitializeAsync()` and `ShowAsync()` complete without throwing.

Add:

`B4U.Platform.Windows/WindowsNativeNotificationService.cs`

Behavior:

- Runtime guard with `OperatingSystem.IsWindowsVersionAtLeast(10)`.
- Initialize Windows toast identity before showing notifications.
- Create a stable AppUserModelID.
- Create or update the Start Menu shortcut for unpackaged toast support.
- Send Windows toast notification.
- Subscribe to activation/dismissal events if the selected Windows library supports them.
- Route activation to `AppNotificationAction` through a separate helper.
- Catch and log failures. Never crash the app because a toast failed.

Recommended AppUserModelID:

```text
B4U.Desktop
```

Shortcut target:

- Use `Process.GetCurrentProcess().MainModule?.FileName`.
- Shortcut location:

```text
%APPDATA%\Microsoft\Windows\Start Menu\Programs\B4U.lnk
```

Important:

- Do not include passwords, tickets, or full local file paths in toast content.
- Do not block the UI thread while creating shortcuts or sending notifications.
- Use `Dispatcher.UIThread.Post` only for UI activation actions after click.

## Windows Implementation Options

Do this small spike first:

1. Add a local branch or temporary commit.
2. Try compiling a minimal Windows toast class from `B4U/Services/WindowsNativeNotificationService.cs`.
3. Prefer a maintained Windows toast package if it supports B4U's target and unpackaged desktop activation.
4. If package compatibility is weak, adapt the small `DesktopNotificationsFixed` Windows backend concepts:
   - `SetCurrentProcessExplicitAppUserModelID`
   - Start Menu `.lnk` creation with AppUserModelID
   - toast XML generation
   - activation/dismissal event mapping
5. Run `.\scripts\b4u.ps1 -Task Build`.
6. Remove spike-only code before implementing the real phase.

Compatibility decision:

- `B4U/B4U.csproj` stays on `net10.0`.
- `B4U.Platform.Windows/B4U.Platform.Windows.csproj` targets the Windows framework.
- `B4U` loads the Windows backend dynamically when running on Windows.
- The Windows platform project is copied to the app output by the B4U build on Windows.

## DI Registration

Update:

`B4U/Composition/InfrastructureRegistrations.cs`

Register:

```csharp
SplatRegistrations.RegisterLazySingleton<IWindowActivityService, WindowActivityService>();
```

Register native notification service with a loader:

```csharp
Locator.CurrentMutable.RegisterLazySingleton(
    () => OperatingSystem.IsWindows()
        ? NativeNotificationServiceLoader.Create(
            Locator.Current.GetService<UserSettings>()!,
            Locator.Current.GetService<Serilog.ILogger>()!)
        : new UnsupportedNativeNotificationService(),
    typeof(INativeNotificationService));
```

Adjust constructor parameters to match final implementation.

Update `NotificationService` registration from simple generated registration to explicit factory if needed because it will have more dependencies.

App startup:

- Native notification service can initialize lazily on first native notification.
- Better first version: initialize during app service startup and log availability once.
- Do not fail app startup if initialization fails.

## Settings UI

Create:

`B4U/Views/Dialogs/Settings/NotificationsSettingsPageView.axaml`

Create:

`B4U/Views/Dialogs/Settings/NotificationsSettingsPageView.axaml.cs`

The code-behind must only call `InitializeComponent()`.

Update:

`B4U/ViewModels/Dialogs/SettingsDialogViewModel.cs`

Add `SettingsPageId.Notifications`.

Add sidebar page:

```csharp
new SettingsPageOption(
    SettingsPageId.Notifications,
    "Notifications",
    "Native OS notification routing",
    AppIconKeys.SettingsPageNotifications),
```

Add selected-page projection:

```csharp
public bool IsNotificationsPageSelected => SelectedPage?.Id == SettingsPageId.Notifications;
```

Raise it in the `SelectedPage` subscription.

Add staged properties:

- `NativeNotificationsEnabled`
- `SelectedNativeNotificationDeliveryMode`
- `MinimumOperationDurationSeconds`
- `RepeatedFailureThrottleSeconds`
- `NativeNotificationShowActionButtons`
- `NotifySyncCompleted`
- `NotifyLongRunningOperationCompleted`
- `NotifyOperationFailed`
- `NotifyAuthenticationRequired`
- `NotifyConnectionStatus`
- `NotifyReviewUpdates`
- `NativeNotificationPlatformStatus`

Add original fields for every staged value.

Add option collection:

```csharp
public ObservableCollection<NativeNotificationDeliveryMode> NativeNotificationDeliveryModeOptions { get; } =
[
    NativeNotificationDeliveryMode.WhenAppInactive,
    NativeNotificationDeliveryMode.Always,
    NativeNotificationDeliveryMode.WarningsAndErrorsOnly
];
```

Add a command:

```csharp
[ReactiveCommand]
private async Task SendTestNativeNotification()
```

The test command should call `INotificationService.NotifyAsync(...)` with:

- `Title = "B4U Notifications"`
- `Message = "Native notifications are configured correctly."`
- `Severity = AppNotificationSeverity.Info`
- `Category = AppNotificationCategory.General`
- `AllowNativeNotification = true`

For this command only, allow category `General` if enabled notifications are on. If general is not a persisted category, the router can special-case test notifications.

Update `UpdateHasChanges()` to include all native notification staged values.

Update `OnOKAsync()`:

- Copy staged values into `_userSettings.NativeNotifications`.
- Save user settings through existing `_userSettings.Save()`.
- Log a summary without sensitive values.

Update `OnCancelAsync()`:

- No preview state is applied for native notifications, so no revert work is needed beyond existing behavior.

Update:

`B4U/Views/Dialogs/SettingsDialogView.axaml`

Add the new page control in the existing settings page grid:

```xml
<settingsViews:NotificationsSettingsPageView IsVisible="{Binding IsNotificationsPageSelected}"/>
```

Keep compiled bindings and `x:DataType`.

Suggested XAML structure for `NotificationsSettingsPageView.axaml`:

```xml
<UserControl ... x:DataType="vm:SettingsDialogViewModel">
    <Border Background="{DynamicResource AppBrush.Surface.Secondary}"
            CornerRadius="8"
            Padding="14"
            IsVisible="{Binding IsNotificationsPageSelected}">
        <StackPanel Spacing="16">
            <Grid ColumnDefinitions="*,Auto">
                <StackPanel Grid.Column="0" Spacing="4">
                    <TextBlock Text="Enable Native Notifications" Classes="Subtitle"/>
                    <TextBlock Text="{Binding NativeNotificationPlatformStatus}"
                               Classes="Tertiary"
                               TextWrapping="Wrap"
                               FontSize="{DynamicResource AppVar.FontSize.Small}"/>
                </StackPanel>
                <ToggleSwitch Grid.Column="1"
                              IsChecked="{Binding NativeNotificationsEnabled}"
                              VerticalAlignment="Center"
                              OnContent=""
                              OffContent=""/>
            </Grid>

            <StackPanel Spacing="12" IsEnabled="{Binding NativeNotificationsEnabled}">
                <StackPanel Spacing="6">
                    <TextBlock Text="Delivery Mode" Classes="Subtitle"/>
                    <ComboBox ItemsSource="{Binding NativeNotificationDeliveryModeOptions}"
                              SelectedItem="{Binding SelectedNativeNotificationDeliveryMode}"/>
                </StackPanel>

                <Grid ColumnDefinitions="*,Auto" ColumnSpacing="16">
                    <TextBlock Grid.Column="0"
                               Text="Minimum operation duration before completion notifications"
                               TextWrapping="Wrap"/>
                    <NumericUpDown Grid.Column="1"
                                   Minimum="0"
                                   Maximum="3600"
                                   Value="{Binding MinimumOperationDurationSeconds}"/>
                </Grid>

                <Grid ColumnDefinitions="*,Auto" ColumnSpacing="16">
                    <TextBlock Grid.Column="0"
                               Text="Repeated failure throttle in seconds"
                               TextWrapping="Wrap"/>
                    <NumericUpDown Grid.Column="1"
                                   Minimum="0"
                                   Maximum="3600"
                                   Value="{Binding RepeatedFailureThrottleSeconds}"/>
                </Grid>

                <CheckBox IsChecked="{Binding NativeNotificationShowActionButtons}"
                          Content="Show action buttons when the platform supports them"/>

                <TextBlock Text="Notify Me About" Classes="Subtitle"/>
                <CheckBox IsChecked="{Binding NotifySyncCompleted}" Content="Sync completed"/>
                <CheckBox IsChecked="{Binding NotifyLongRunningOperationCompleted}" Content="Long-running operation completed"/>
                <CheckBox IsChecked="{Binding NotifyOperationFailed}" Content="Operation failed"/>
                <CheckBox IsChecked="{Binding NotifyAuthenticationRequired}" Content="Authentication required"/>
                <CheckBox IsChecked="{Binding NotifyConnectionStatus}" Content="Connection status changes"/>
                <CheckBox IsChecked="{Binding NotifyReviewUpdates}" Content="Review updates"/>

                <Button Content="Send Test Notification"
                        Command="{Binding SendTestNativeNotificationCommand}"/>
            </StackPanel>
        </StackPanel>
    </Border>
</UserControl>
```

Before implementation, replace raw numeric XAML values where project style requires `AppVar.*` tokens. Match the nearby settings pages.

Update icon resources:

- `B4U/Common/AppIconKeys.cs`
  - Add `SettingsPageNotifications = "AppIcon.SettingsPage.Notifications"`
- `B4U/Styles/AppIconResources.axaml`
  - Map to an existing notification/bell icon from Optris/MaterialDesign.

## Notification Producers

Add native-eligible notifications only at workflow boundaries.

Recommended first producers:

- `B4U/Services/Workflows/SyncWorkflowService.cs`, or the existing sync owner if named differently
  - On successful sync completion:
    - category `SyncCompleted`
    - severity `Success`
    - include file count/summary only
    - action `OpenPending` or `OpenCommandLog`
- `B4U/Services/Workflows/ReconcileWorkflowService.cs`
  - On completion:
    - category `LongRunningOperationCompleted`
    - severity `Success`
    - include count of preview/add/edit/delete items
    - action `OpenPending`
- `B4U/Services/Workflows/UndoWorkflowService.cs`
  - On completion/failure:
    - category `LongRunningOperationCompleted` or `OperationFailed`
    - action `OpenCommandLog`
- `B4U/Services/PerforceAuthenticationService.cs`
  - When user action is required and app is inactive:
    - category `AuthenticationRequired`
    - severity `Warning`
    - action `OpenConnectionManager`
- `B4U/Services/ConnectionManager.cs`
  - Optional connection switch success/failure:
    - category `ConnectionStatus`
    - default disabled
- Swarm/code review refresh paths
  - Optional review update:
    - category `ReviewUpdate`
    - default disabled

Avoid:

- Raw depot path lists.
- Full local workspace paths.
- Passwords, tickets, or credentials.
- Notification per file.
- Notification per command-log entry.

## Activation Actions

Add:

`B4U/Services/NativeNotificationActivationService.cs`

Responsibilities:

- Receive `AppNotificationAction`.
- Show/activate the main window.
- Navigate to the requested surface.

Dependencies:

- `ITrayIconService` or a smaller `IMainWindowActivationService`
- `IDialogService`
- `DockFactory`
- `PendingViewModel`
- `CommandLogViewModel`
- `ProgressQueueViewModel`

Action handling:

- `OpenB4U`: show main window.
- `OpenPending`: show main window, activate `PendingViewModel`.
- `OpenProgressDetails`: show main window, then `IDialogService.ShowProgressQueueDialogAsync(...)`.
- `OpenCommandLog`: show main window, activate `CommandLogViewModel`.
- `OpenConnectionManager`: show main window, open connection manager dialog.
- `OpenCodeReview`: show main window, activate code review tool if registered.

If Windows activation callbacks are not reliable in the first implementation:

- Still include action metadata in `AppNotificationRequest`.
- Show the notification without action buttons.
- Log activation as unsupported.
- Leave activation service ready for a follow-up PR.

## Implementation Phases

### Phase 0: Windows API Spike

Purpose: prove the Windows toast API compiles and runs with B4U's current `net10.0` app target.

Tasks:

1. Load `agents/AGENTS_TESTING_BUILD.md`.
2. Create a temporary branch or keep changes uncommitted.
3. Add the minimum package/API usage needed to compile one Windows toast class.
4. Runtime-guard all Windows calls with `OperatingSystem.IsWindowsVersionAtLeast(10)`.
5. Run:

```powershell
.\scripts\b4u.ps1 -Task Build
```

6. If compile succeeds, remove spike code and start Phase 1.
7. If compile fails because Windows APIs require a Windows TFM, report the tradeoff before changing project targets.

Acceptance:

- We know whether B4U can keep `net10.0`.
- We know which package/API path to use for Windows.

### Phase 1: Settings and Models

Files:

- `B4U/Configuration/NativeNotificationSettings.cs`
- `B4U/Configuration/UserSettings.cs`
- `B4U/Models/Notifications/AppNotificationRequest.cs`

Tasks:

1. Add settings model and clone methods.
2. Add `UserSettings.NativeNotifications`.
3. Update copy constructor.
4. Add notification request/action models.
5. Add XML docs for all public APIs.

Acceptance:

- Existing settings deserialize with defaults.
- New settings serialize into `usersettings.json`.
- `UserSettings` copy constructor preserves native notification settings.

### Phase 2: Interfaces and No-Op Service

Files:

- `B4U/Services/Base/INativeNotificationService.cs`
- `B4U/Services/Base/IWindowActivityService.cs`
- `B4U/Services/UnsupportedNativeNotificationService.cs`
- `B4U/Services/WindowActivityService.cs`
- `B4U/Composition/InfrastructureRegistrations.cs`

Tasks:

1. Add service interfaces.
2. Add unsupported no-op implementation.
3. Add window activity service.
4. Register services in DI.
5. Ensure startup logs availability once.

Acceptance:

- Non-Windows platforms use the no-op service.
- No-op service never throws.
- App still starts with native notifications enabled in settings even when unsupported.

### Phase 3: NotificationService Routing

Files:

- `B4U/Services/Base/INotificationService.cs`
- `B4U/Services/NotificationService.cs`
- test stubs implementing `INotificationService`

Tasks:

1. Add `NotifyAsync(AppNotificationRequest request)`.
2. Keep existing methods as wrappers.
3. Preserve `NotifyInteraction` behavior.
4. Add native routing policy.
5. Add throttling for repeated failures.
6. Update test fakes/stubs.

Acceptance:

- Existing callers compile.
- Existing in-app notifications behave as before.
- Native service is called only for explicit native-eligible requests.
- Routing respects settings, window activity, category enablement, duration threshold, and throttling.

### Phase 4: Windows Service

Files:

- `B4U/Services/WindowsNativeNotificationService.cs`
- optional `B4U/Services/WindowsToastApplicationIdentityService.cs`
- optional `B4U/Services/WindowsToastShortcutService.cs`
- optional `B4U/Services/NativeNotificationActivationService.cs`
- `THIRD_PARTY_NOTICES.md` if code is copied/adapted

Tasks:

1. Implement Windows availability checks.
2. Set `AppUserModelID`.
3. Create/update Start Menu shortcut.
4. Convert `AppNotificationRequest` to Windows toast content.
5. Send toast.
6. Add action buttons only when enabled and supported.
7. Handle activation if available.
8. Catch/log failures.

Acceptance:

- Windows 10+ can send a test notification.
- Windows notification failure does not crash B4U.
- Unsupported Windows versions report unavailable.
- Activation either works or is explicitly logged as unsupported.

### Phase 5: Settings Dialog UI

Files:

- `B4U/ViewModels/Dialogs/SettingsDialogViewModel.cs`
- `B4U/Views/Dialogs/SettingsDialogView.axaml`
- `B4U/Views/Dialogs/Settings/NotificationsSettingsPageView.axaml`
- `B4U/Views/Dialogs/Settings/NotificationsSettingsPageView.axaml.cs`
- `B4U/Common/AppIconKeys.cs`
- `B4U/Styles/AppIconResources.axaml`

Tasks:

1. Add `Notifications` settings page.
2. Add staged properties and original values.
3. Add change tracking.
4. Add save behavior.
5. Add test notification command.
6. Add settings page XAML.
7. Add icon key and resource mapping.

Acceptance:

- Settings dialog shows a Notifications page.
- User can enable/disable native notifications.
- User can choose delivery mode.
- User can enable/disable categories.
- User can set minimum duration and throttle values.
- Save persists settings.
- Cancel discards edits.
- Test notification uses native notification route.

### Phase 6: Workflow Producers

Files:

- Existing workflow services under `B4U/Services/Workflows/`
- `B4U/Services/PerforceAuthenticationService.cs`
- optional `B4U/Services/ConnectionManager.cs`
- optional Swarm/code review services

Tasks:

1. Add native-eligible request for sync completion.
2. Add native-eligible request for long-running operation completion.
3. Add native-eligible request for operation failure where not already surfaced well.
4. Add native-eligible authentication-required notification.
5. Include `OperationDuration` for completion categories.
6. Include useful action metadata.

Acceptance:

- Sync completion can produce one native notification when settings allow.
- Long-running operation completion respects minimum duration.
- Failures are throttled.
- Notifications include summary counts, not long file/path lists.

### Phase 7: Tests and Manual Verification

Unit tests:

- `UserSettings` copy constructor preserves native notification settings.
- `NotificationService` does not call native service for legacy wrappers unless explicitly native-eligible.
- `NotificationService` routes native notification when enabled, category enabled, and app inactive.
- `NotificationService` suppresses native notification when disabled.
- `NotificationService` suppresses completion notification below minimum duration.
- `NotificationService` throttles repeated failures.
- `UnsupportedNativeNotificationService` is safe no-op.
- `SettingsDialogViewModel` save copies all native notification settings.
- `SettingsDialogViewModel` cancel does not save staged native notification settings.

Manual Windows verification:

1. Start B4U with native notifications disabled.
2. Confirm no native notification is sent by normal workflow completion.
3. Enable native notifications in Settings.
4. Click Send Test Notification.
5. Confirm Windows toast appears.
6. Hide or deactivate B4U.
7. Run a sync or representative long-running workflow.
8. Confirm one completion notification appears.
9. Bring B4U active.
10. Confirm `WhenAppInactive` suppresses success/info native notifications.
11. Switch mode to `Always`.
12. Confirm native notification appears while B4U is active.
13. Trigger repeated failure.
14. Confirm throttle suppresses duplicates.
15. Click a toast/action button if implemented.
16. Confirm B4U opens the relevant surface.

Build command:

```powershell
.\scripts\b4u.ps1 -Task Build
```

Test command:

```powershell
.\scripts\b4u.ps1 -Task Test
```

## Privacy and Security

- Never include passwords, tickets, or raw credential values.
- Avoid full local file paths.
- Avoid large depot path lists.
- Prefer counts and short workflow summaries.
- Do not persist notification history.
- Do not log raw native payload XML unless a future diagnostic setting explicitly allows it.
- Keep Windows shortcut creation scoped to B4U's Start Menu shortcut path.

## Risks and Mitigations

- Risk: Windows toast APIs require changing B4U to a Windows-specific target framework.
  - Mitigation: run Phase 0 first and get approval before target changes.
- Risk: Unmaintained notification libraries become hard dependencies.
  - Mitigation: use B4U-owned interfaces and borrow only minimal code after license review.
- Risk: Notification spam during large syncs.
  - Mitigation: workflow-level producers only, category settings, duration threshold, throttling.
- Risk: Native notification failures crash workflows.
  - Mitigation: catch/log all native service failures and keep in-app notification path independent.
- Risk: Settings dialog grows too large.
  - Mitigation: separate `NotificationsSettingsPageView.axaml` page following current settings-page pattern.
- Risk: Users expect native notifications to work on macOS/Linux.
  - Mitigation: settings page reports platform availability; unsupported services are explicit no-ops.

## Open Questions

- Should native notifications default to enabled for new users after onboarding, while staying disabled for existing users?
- Should B4U expose quiet hours later?
- Should Windows notification activation open a single existing B4U process if the toast launches a new process?
- Should notification categories eventually be per-tool, or is the global category model enough?
- Should native notifications be tied into tray menu category toggles later?

## Suggested First PR Scope

Keep the first implementation PR small:

1. Add settings/model objects.
2. Add interfaces and unsupported no-op service.
3. Extend `NotificationService` with typed native-eligible requests.
4. Add Settings dialog Notifications page.
5. Add Windows test notification support.
6. Add unit tests for routing and settings.

Defer workflow producers and click activation to the second PR if the Windows toast compatibility work takes longer than expected.
