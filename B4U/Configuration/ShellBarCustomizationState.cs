using System.Collections.Generic;

namespace B4U.Configuration;

/// <summary>
/// Persists stable-key ordering and visibility for one shell-bar surface.
/// </summary>
public sealed class ShellBarCustomizationState
{
    /// <summary>
    /// Gets or sets stable launcher keys in the user's preferred order.
    /// </summary>
    public List<string> Order { get; set; } = [];

    /// <summary>
    /// Gets or sets stable launcher keys hidden from the compact surface.
    /// </summary>
    public List<string> Hidden { get; set; } = [];

    /// <summary>
    /// Creates an independent copy of this state.
    /// </summary>
    public ShellBarCustomizationState Clone() => new()
    {
        Order = [.. Order],
        Hidden = [.. Hidden]
    };
}
