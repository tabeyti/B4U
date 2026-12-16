using Avalonia;
using Avalonia.Xaml.Interactivity;
using MarkView.Avalonia;

namespace B4U.Behaviors;

/// <summary>
/// Compatibility behavior that binds a string to a <see cref="MarkdownViewer"/>.
/// New markup should bind <see cref="MarkdownViewer.Markdown"/> directly.
/// </summary>
public sealed class MarkdownTextBehavior : Behavior<MarkdownViewer>
{
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<MarkdownTextBehavior, string?>(nameof(Text));

    /// <summary>
    /// The markdown text to render. Bind this to a ViewModel string property.
    /// </summary>
    public string? Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    protected override void OnAttached()
    {
        base.OnAttached();

        if (AssociatedObject is not null)
        {
            AssociatedObject.Markdown = Text ?? string.Empty;
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == TextProperty)
        {
            ApplyText(change.GetNewValue<string?>());
        }
    }

    private void ApplyText(string? text)
    {
        if (AssociatedObject is not null)
        {
            AssociatedObject.Markdown = text ?? string.Empty;
        }
    }
}
