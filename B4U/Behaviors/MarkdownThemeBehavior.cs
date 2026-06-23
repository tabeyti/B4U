using System;
using Avalonia;
using Avalonia.Styling;
using LiveMarkdown.Avalonia;
using Semi.Avalonia;
using TextMateSharp.Grammars;

namespace B4U.Behaviors;

/// <summary>
/// Applies B4U theme-aware Markdown renderer settings that cannot be expressed
/// through LiveMarkdown's color resource keys.
/// </summary>
public static class MarkdownThemeBehavior
{
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<MarkdownRenderer, bool>(
            "IsEnabled",
            typeof(MarkdownThemeBehavior));

    static MarkdownThemeBehavior()
    {
        IsEnabledProperty.Changed.AddClassHandler<MarkdownRenderer>(OnIsEnabledChanged);
    }

    /// <summary>
    /// Gets whether B4U theme-aware renderer settings are enabled.
    /// </summary>
    public static bool GetIsEnabled(MarkdownRenderer renderer) => renderer.GetValue(IsEnabledProperty);

    /// <summary>
    /// Sets whether B4U theme-aware renderer settings are enabled.
    /// </summary>
    public static void SetIsEnabled(MarkdownRenderer renderer, bool value) => renderer.SetValue(IsEnabledProperty, value);

    private static void OnIsEnabledChanged(MarkdownRenderer renderer, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.GetNewValue<bool>())
        {
            renderer.ActualThemeVariantChanged -= OnActualThemeVariantChanged;
            renderer.ActualThemeVariantChanged += OnActualThemeVariantChanged;
            ApplyTheme(renderer);
            return;
        }

        renderer.ActualThemeVariantChanged -= OnActualThemeVariantChanged;
    }

    private static void OnActualThemeVariantChanged(object? sender, EventArgs args)
    {
        if (sender is MarkdownRenderer renderer && GetIsEnabled(renderer))
        {
            ApplyTheme(renderer);
        }
    }

    private static void ApplyTheme(MarkdownRenderer renderer)
    {
        ThemeVariant? theme = renderer.ActualThemeVariant;
        renderer.CodeBlockColorTheme = IsLightCodeTheme(theme) ? ThemeName.LightPlus : ThemeName.DarkPlus;
    }

    private static bool IsLightCodeTheme(ThemeVariant? theme)
    {
        return Equals(theme, ThemeVariant.Light)
            || Equals(theme, ThemeVariant.Default)
            || Equals(theme, SemiTheme.Desert);
    }
}
