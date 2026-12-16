namespace B4U.Services.Base;

/// <summary>
/// Applies user-configured icon overrides to the active Avalonia application resources.
/// Reads from <see cref="B4U.Configuration.UiCustomizationSettings.Icons"/>.
/// </summary>
public interface IUiCustomizationService
{
    /// <summary>
    /// Applies icon overrides from user settings to application resources.
    /// Called once at startup after theme initialization.
    /// </summary>
    void ApplyOverrides();

    /// <summary>
    /// Reapplies all icon overrides. Call after a base Semi theme change
    /// to ensure user overrides are re-layered on top of the new base.
    /// </summary>
    void ReapplyAll();
}
