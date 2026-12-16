using System.Collections.Generic;

namespace B4U.Configuration;

/// <summary>
/// User-overridable UI customization values keyed by app-owned semantic resource names.
/// </summary>
public class UiCustomizationSettings
{
    /// <summary>
    /// Icon overrides keyed by AppIcon.* resource name.
    /// Values are mdi-* icon provider strings (e.g., "mdi-home").
    /// </summary>
    public Dictionary<string, string> Icons { get; set; } = new();
}
