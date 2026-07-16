# Native Notifications

B4U can send operating-system notifications in addition to its normal in-app messages. Native notifications are optional and currently supported on Windows.

Configure them under **Settings > Notifications**:

- enable or disable native delivery;
- notify only while B4U is inactive, always, or primarily for warnings and errors;
- suppress short-operation completions;
- throttle repeated failures;
- enable supported action buttons; and
- choose categories such as sync completion, failures, authentication, connection, and review updates.

Use **Send Test Notification** to verify the current settings. Native delivery failures are logged and do not prevent the in-app notification from appearing.

## Known Limitations

- Not every workflow currently opts into native delivery.
- Activating a toast does not deep-link back into a B4U tool.
- macOS and Linux native backends are not available.

See [Logs and Diagnostics](../troubleshooting/logs.md) when a test notification fails.
