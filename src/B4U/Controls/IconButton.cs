using System;

namespace B4U.Controls;

/// <summary>
/// Compatibility alias for the shared B4U UI icon button.
/// TODO: This should die once all references are updated to use the shared B4U.UI.Controls.IconButton class directly
/// </summary>
public class IconButton : B4U.UI.Controls.IconButton
{
    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(B4U.UI.Controls.IconButton);
}
