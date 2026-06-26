# Authentication Feature

**Status**: Implemented

## Overview

B4U implements automatic authentication handling when Perforce commands fail due to invalid or expired passwords. When a password or expired-session error is detected, a non-blocking password dialog appears so users can re-authenticate without restarting the application.

---

## Architecture

### Callback Pattern

The authentication system uses a callback pattern at the `PerforceService` native execution level:

```csharp
// In B4U.Perforce/PerforceService.cs
public Func<string, string, Task<bool>>? LoginRequestCallback { get; set; }
```

The callback signature is: `(user, client) => Task<bool>`

### Flow

```
Extension Method (e.g., GetChanges)
    v
calls svc.RunAsync("changes", [...])
    v
calls RunNativeAsync("changes", [...])
    v
[Password Error Detected?]
    v Yes
calls LoginRequestCallback(user, client)
    v
PerforceAuthenticationService shows dialog
    v
User enters password
    v
Run p4 login and refresh tickets
    v
Retry command with the stale password cleared
    v
Success -> return to extension method
```

---

## Components

### PerforceAuthenticationService

**File:** `B4U/Services/PerforceAuthenticationService.cs`

Manages the authentication flow and dialog coordination:
- Shows password dialog (overlay modal)
- Prevents duplicate prompts for concurrent failures
- Clears stale connection passwords after successful ticket login
- Coordinates with PerforceService callback

### PasswordDialog

**File:** `B4U/Views/Dialogs/PasswordDialog.axaml`

Modern UI dialog with:
- Username and Client context (read-only)
- Masked password input
- Optional password reveal toggle
- Clear error messages if validation fails
- Working indicator during authentication

### PerforceService Changes

- Added `LoginRequestCallback` property
- Added authentication retry detection for expired sessions and password failures
- Runs native tagged, raw, and progress commands through the authentication retry executor where appropriate
- Discards native pooled connections after recoverable transport resets so retries do not reuse a broken `ClientApi` handle
- Pattern detection: `{"data":"Perforce password (P4PASSWD) invalid or unset."}`

---

## User Experience

1. **User performs an operation** (e.g., sync files, get changes, shelve)
2. **Command fails** due to expired/invalid password
3. **Dialog appears automatically** as a non-blocking overlay
4. **User enters password** and clicks "Authenticate"
5. **Command retries automatically** with new password
6. **Operation completes** as if nothing happened

---

## For Developers

### No Code Changes Required

The authentication flow works automatically for all existing code that uses `PerforceServiceExtensions` methods:

```csharp
// This code requires NO changes - authentication happens automatically
var changes = await _perforceService.GetChanges("//depot/...");
var shelveResult = await _perforceService.ShelveAsync(changeId, files);
var openedFiles = await _perforceService.OpenedAsync(changeId);
```

### Key Features

- **Automatic Detection**: Detects password errors in Perforce responses
- **Non-Blocking UI**: Password prompt doesn't block the UI thread
- **Retry Logic**: Up to 3 retry attempts after successful authentication
- **Single Prompt**: Only one password prompt shown for concurrent failures
- **Ticket-Based Login**: Successful prompts create/refresh P4 tickets and clear stale stored passwords
- **Startup Preflight**: Restored connections must pass `p4 login -s` before any tool startup queries run
- **Ticket Retry**: Commands retried after login drop stale password values and use the newly-created ticket
- **Transport Reset Recovery**: Native `TCP send failed`, `WSAECONNRESET`, and connection-reset failures discard the pooled connection before retrying, allowing the next attempt to surface normal expired-session handling.

---

## P4 Login (Ticket-Based Authentication)

The native layer supports `p4 login` with ticket-based authentication via an InputData callback:

```cpp
// In perforce_native.cpp
typedef void (*P4InputCb)(char* buffer, int maxLen, void* userData);
```

This enables proper ticket-based authentication instead of passing passwords with every command.

---

## TODO / Planning

### Known Issues
1. Connections to some servers (e.g., edge servers) aren't working properly
2. Not all tools refresh following successful re-authentication (e.g. dialog)

### Future Enhancements
- SSO/SAML authentication support
- Credential manager integration (Windows Credential Manager, macOS Keychain)
- Multi-factor authentication support
