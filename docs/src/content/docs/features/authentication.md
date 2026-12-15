# Authentication

B4U detects expired or invalid Perforce credentials and prompts for a password without requiring an application restart.

## Reauthentication Flow

1. A Perforce operation reports an authentication failure.
2. B4U opens a non-blocking password dialog.
3. Enter the password and select **Authenticate**. The field masks your password by default.
4. B4U performs ticket-based `p4 login` authentication and retries the interrupted command.

Concurrent authentication failures share the same prompt so several tools do not open competing dialogs. Passwords are used for login and are not passed with every subsequent command.

## Known Limitations

- Some edge-server configurations may not authenticate correctly.
- A tool or dialog that was already open may require a manual refresh after reauthentication.

For connection diagnosis, see [Perforce Connection Issues](../troubleshooting/perforce-connection.md).
