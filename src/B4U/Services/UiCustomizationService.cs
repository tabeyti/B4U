using Avalonia;
using B4U.Configuration;
using B4U.Services.Base;

namespace B4U.Services;

/// <summary>
/// Applies user-configured icon overrides to app-owned semantic UI resources.
/// Reads from <see cref="UserSettings.UiCustomization"/>.
/// </summary>
public sealed class UiCustomizationService : IUiCustomizationService
{
    private readonly UserSettings _userSettings;

    public UiCustomizationService(UserSettings userSettings)
    {
        _userSettings = userSettings;
    }

    /// <inheritdoc />
    public void ApplyOverrides()
    {
        Application? app = Application.Current;
        if (app == null) return;

        foreach ((string resourceKey, string iconValue) in _userSettings.UiCustomization.Icons)
        {
            if (string.IsNullOrWhiteSpace(resourceKey) || string.IsNullOrWhiteSpace(iconValue))
            {
                continue;
            }

            app.Resources[resourceKey] = iconValue;
        }
    }

    /// <inheritdoc />
    public void ReapplyAll()
    {
        ApplyOverrides();
    }
}
