# Native Notifications

**Status**: First Windows implementation in progress

## Overview

B4U supports native operating-system notifications as an optional second notification surface. Native notifications do not replace the in-app notification overlay; the normal in-window notification path remains the primary feedback mechanism.

The first platform backend is Windows. macOS and Linux are intentionally behind the same service abstraction but do not have platform implementations yet.

## User Settings

Native notifications are configured from Settings > Notifications.

Available settings:

| Setting | Purpose |
|---------|---------|
| Enable native notifications | Turns the OS-level notification route on or off. |
| Delivery mode | Controls whether native notifications appear only when B4U is inactive, always, or primarily for warnings/errors. |
| Minimum operation duration | Suppresses completion notifications for short operations. |
| Repeated failure throttle | Prevents duplicate failure notifications from repeating too quickly. |
| Action buttons | Allows platform action buttons when supported. |
| Categories | Enables or disables sync completion, long-running completion, operation failure, authentication, connection, and review-update notifications. |

The Send Test Notification button sends a normal in-app notification and, when settings and the platform backend allow it, also sends a native Windows notification.

## Routing Rules

Native notifications are deliberately opt-in and conservative.

- Existing notification calls remain in-app only unless they use `AppNotificationRequest` with `AllowNativeNotification = true`.
- Category settings must allow the notification.
- Completion categories must meet the configured minimum duration when an operation duration is supplied.
- `WhenAppInactive` mode requires B4U's main window to be inactive, hidden, or unavailable.
- Repeated operation failures are throttled by a title/message/category fingerprint.
- Native notification failures are logged and do not block the in-app notification.

## Architecture

The main app stays cross-platform. Native notification contracts live in `B4U.NativeNotifications.Abstractions`, while platform-specific implementations live in separate projects.

Current project split:

| Project | Purpose |
|---------|---------|
| `B4U.NativeNotifications.Abstractions` | Notification request models and native notification service interfaces. |
| `B4U.Platform.Windows` | Windows toast backend using `CommunityToolkit.WinUI.Notifications`. |
| `B4U` | Settings UI, routing policy, window activity detection, and dynamic platform loading. |

`NotificationService` is still the central application notification entry point. It logs and shows the in-app notification first, then evaluates native notification routing and calls `INativeNotificationService` only when all policy checks pass.

The Windows backend is loaded dynamically by `NativeNotificationServiceLoader` so the main Avalonia app does not need a Windows-only target framework. The loader resolves the optional platform assembly and its dependencies from the app output directory.

Windows toast notifications include the B4U application icon in the toast body using the `appLogoOverride` image placement. The build copies `B4U/Assets/48.png` to `Assets/48.png` in the app output directory so Visual Studio and CLI builds produce the asset layout expected by the Windows backend.

## Current Limitations

- Workflow producers are not broadly wired yet; the settings test button is the main manual verification path for this slice.
- Toast activation currently logs activation arguments. Deep links back into B4U tools are planned follow-up work.
- macOS and Linux backends are TBD.
- The Windows toast package currently brings a transitive `System.Drawing.Common` warning through NuGet.

## Related Help

- [Tool Settings](tool-settings.md)
- [Logs and Diagnostics](../troubleshooting/logs.md)
