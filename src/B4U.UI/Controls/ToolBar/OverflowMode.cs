namespace B4U.UI.Controls;

/// <summary>
/// Defines how a toolbar item participates in overflow layout.
/// </summary>
public enum OverflowMode
{
    /// <summary>
    /// Keeps the item in the toolbar while space is available.
    /// </summary>
    AsNeeded,

    /// <summary>
    /// Always places the item in the overflow flyout.
    /// </summary>
    Always,

    /// <summary>
    /// Never places the item in the overflow flyout.
    /// </summary>
    Never
}
