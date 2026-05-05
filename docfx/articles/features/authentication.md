# Authentication Feature

**Status**: Implemented

## Overview

B4Uimplements automatic authentication handling when Perforce commands fail due to invalid or expired passwords. When a password error is detected, a non-blocking password dialog appears, allowing users to re-authenticate seamlessly without restarting the application.

---

## Architecture

### Callback Pattern

The authentication system uses a callback pattern at the `PerforceService.RunNativeAsync()` level:

```csharp
// In B4U.Perforce/PerforceService.cs
public Func<string, string, Task<string?>>? PasswordRequestCallback { get; set; }
```

The callback signature is: `(user, client) => Task<password?>`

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
calls PasswordRequestCallback(user, client)
    v
PerforceAuthenticationService shows dialog
    v
User enters password
    v
Update connection password
    v
RunNativeAsync retries with new password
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
- Updates ConnectionManager with new password
- Coordinates with PerforceService callback

### PasswordDialog

**File:** `B4U/Views/Dialogs/PasswordDialog.axaml`

Modern UI dialog with:
- Username and Client context (read-only)
- Masked password input
- "Save password" checkbox (checked by default)
- Clear error messages if validation fails
- Working indicator during authentication

### PerforceService Changes

- Added `PasswordRequestCallback` property
- Added `IsPasswordError()` method to detect auth failures
- Modified `RunNativeAsync()` with retry logic (up to 3 attempts)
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
- **Connection Update**: Updates active connection password on success
- **Startup Preflight**: Restored connections must pass `p4 login -s` before any tool startup queries run
- **Ticket Retry**: Commands retried after login drop stale password values and use the newly-created ticket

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
