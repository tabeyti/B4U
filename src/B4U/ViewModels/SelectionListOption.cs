namespace B4U.ViewModels;

/// <summary>
/// Generic display option for SelectionList controls that show optional icon plus text.
/// </summary>
public sealed class SelectionListOption
{
    /// <summary>
    /// Display text shown in the SelectionList item.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Optional icon glyph/resource value for the SelectionList item.
    /// </summary>
    public string? IconKey { get; }

    /// <summary>
    /// Optional underlying value associated with the displayed option.
    /// </summary>
    public object Value { get; }

    /// <summary>
    /// Whether this option has an icon to render.
    /// </summary>
    public bool HasIcon => !string.IsNullOrWhiteSpace(IconKey);

    public SelectionListOption(string text, object value, string? iconKey = null)
    {
        Text = text;
        Value = value;
        IconKey = iconKey;
    }
}
