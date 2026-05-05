# User Avatar System

The User Avatar system provides profile images for Perforce users throughout B4U. It supports multiple avatar providers and **always returns an avatar** - either from a provider or a generated fallback with the user's initials.

## Architecture

### Provider Interface

`IUserAvatarProvider` defines the contract for avatar sources:

- **ProviderId**: Unique identifier for the provider
- **DisplayName**: Human-readable name
- **Priority**: Lower values are tried first
- **IsEnabled**: Whether the provider is active
- **GetAvatarAsync()**: Fetches the avatar bitmap (returns `null` if not found)
- **GetAvatarUrl()**: Returns the avatar URL without downloading

### Service Layer

`IUserAvatarService` manages avatar retrieval and **always returns a valid bitmap**:

- Coordinates multiple providers in priority order
- If no provider returns an avatar, generates a fallback with user initials
- Caches all avatars for 1 hour
- Provides `GetCurrentUserAvatarAsync()` for the logged-in user
- Supports cache invalidation per user or full clear

### Fallback Avatar Generation

`InitialsAvatarGenerator` creates fallback avatars when no provider returns one:

- Extracts initials from full name (e.g., "John Doe" -> "JD") or username
- Supports username formats like `john.doe`, `john_doe`, `john-doe`
- Uses consistent background colors based on username hash
- Renders circular avatar with white text on colored background

### Current Providers

#### Gravatar (`GravatarAvatarProvider`)

The default provider fetches avatars from [Gravatar](https://gravatar.com) using the MD5 hash of the user's email address (retrieved from Perforce user records).

- **Priority**: 100
- **Requirements**: User must have an email in Perforce; email must be registered with Gravatar
- **Fallback**: Returns `null` if no Gravatar exists (service generates initials avatar)

## UI Integration

### HeaderStatusView

The current user's avatar appears in the header bar on the right side:

- Circular avatar (36x36px) with primary color border
- Shows loading indicator overlay while fetching
- Always displays an avatar (real or generated initials)
- Tooltip displays the username
- Only visible when connected to a Perforce server

## Adding New Providers

1. Create a class implementing `IUserAvatarProvider`
2. Set an appropriate `Priority` (lower = tried first)
3. Register in `UserAvatarService` constructor or via `RegisterProvider()`

Example:
```csharp
public class CompanyAvatarProvider : IUserAvatarProvider
{
    public string ProviderId => "company";
    public string DisplayName => "Company Directory";
    public int Priority => 50; // Try before Gravatar
    public bool IsEnabled => true;

    public async Task<Bitmap?> GetAvatarAsync(
        string? email, string? username, int size, CancellationToken ct)
    {
        // Fetch from internal company directory
        // Return null if not found - service will generate initials fallback
    }
}
```

## Files

| File | Purpose |
|------|---------|
| `Services/Base/IUserAvatarProvider.cs` | Provider interface |
| `Services/Base/IUserAvatarService.cs` | Service interface (always returns bitmap) |
| `Services/Avatars/GravatarAvatarProvider.cs` | Gravatar implementation |
| `Services/Avatars/InitialsAvatarGenerator.cs` | Fallback avatar generator |
| `Services/UserAvatarService.cs` | Service implementation with caching |
| `ViewModels/HeaderStatusViewModel.cs` | Header integration |
| `Views/HeaderStatusView.axaml` | Header UI with avatar display |

## Future Enhancements

- Settings UI to enable/disable providers
- Custom avatar upload support
- Avatar display in other views (history, users tool, etc.)
- Provider-specific configuration (e.g., company directory URL)
