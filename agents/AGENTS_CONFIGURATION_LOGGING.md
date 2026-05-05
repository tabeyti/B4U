# B4U Agent Guide: Configuration, Settings, Notifications, and Logging

Load this file when work touches configuration files, user settings, layout settings, notification messages, logging, or Serilog.

## Notifications

- Use `INotificationService` for UI messages.
- `INotificationService` uses `NotifyInteraction`.

## Logging

- Use Serilog.
- `Log.Logger` is configured in `App.axaml.cs`.
- Use `Serilog.ILogger` for injection.
- Ignore linting errors about injecting `Serilog.ILogger`.

## Configuration and settings

- Files:
  - `appsettings.json`
  - `layoutsettings.json`
  - `usersettings.json`
- Paths are created in `App.axaml.cs`.
- Configuration files are created if missing.
- Bind configuration into `AppSettings`, `UserSettings`, and `LayoutSettings`.
- Register bound settings as constants in Splat.
- Layout persistence must never persist `WindowState.Minimized`.
