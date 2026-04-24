using System.Collections.Generic;

namespace B4U.Configuration;

/// <summary>
/// User-overridable UI customization values keyed by app-owned semantic resource names.
/// </summary>
public class UiCustomizationSettings
{
    /// <summary>
    /// Optional icon overrides keyed by semantic resource name (for example, AppIcon.Settings).
    /// </summary>
    public Dictionary<string, string> Icons { get; set; } = new();

    /// <summary>
    /// Optional brush overrides keyed by semantic resource name (for example, AppBrush.Accent).
    /// Values may be hex colors or existing application resource keys.
    /// </summary>
    public Dictionary<string, string> Brushes { get; set; } = new();
}
