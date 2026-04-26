using System;
using Avalonia;
using Avalonia.Xaml.Interactivity;
using LiveMarkdown.Avalonia;

namespace B4U.Behaviors;

/// <summary>
/// Behavior that bridges a bindable <see cref="Text"/> string to a
/// <see cref="MarkdownRenderer.MarkdownBuilder"/> (<see cref="ObservableStringBuilder"/>).
/// Use inside DataTemplates where you cannot wire the renderer from code-behind.
/// </summary>
public sealed class MarkdownTextBehavior : Behavior<MarkdownRenderer>
{
    public static readonly StyledProperty<string?> TextProperty =
        AvaloniaProperty.Register<MarkdownTextBehavior, string?>(nameof(Text));

    private ObservableStringBuilder? _builder;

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

        if (AssociatedObject is null) return;

        _builder = new ObservableStringBuilder();
        AssociatedObject.MarkdownBuilder = _builder;
        ApplyText(Text);
    }

    protected override void OnDetaching()
    {
        _builder = null;
        base.OnDetaching();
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
        if (_builder is null) return;
        _builder.Clear();
        if (!string.IsNullOrEmpty(text))
        {
            _builder.Append(text);
        }
    }
}
