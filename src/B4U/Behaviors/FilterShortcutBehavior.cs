using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System;

namespace B4U.Behaviors;

/// <summary>
/// Toggles a tool's filter surface and focuses its primary filter when Ctrl+F is pressed.
/// </summary>
public static class FilterShortcutBehavior
{
    public static readonly AttachedProperty<string?> TargetNameProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>(
            "TargetName",
            typeof(FilterShortcutBehavior));

    public static readonly AttachedProperty<string?> ExpanderNameProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>(
            "ExpanderName",
            typeof(FilterShortcutBehavior));

    static FilterShortcutBehavior()
    {
        TargetNameProperty.Changed.AddClassHandler<Control>(OnTargetNameChanged);
    }

    /// <summary>
    /// Gets the name of the filter input that receives focus.
    /// </summary>
    public static string? GetTargetName(Control control) => control.GetValue(TargetNameProperty);

    /// <summary>
    /// Sets the name of the filter input that receives focus.
    /// </summary>
    public static void SetTargetName(Control control, string? value) => control.SetValue(TargetNameProperty, value);

    /// <summary>
    /// Gets the optional name of the expander that contains the filter input.
    /// </summary>
    public static string? GetExpanderName(Control control) => control.GetValue(ExpanderNameProperty);

    /// <summary>
    /// Sets the optional name of the expander that contains the filter input.
    /// </summary>
    public static void SetExpanderName(Control control, string? value) => control.SetValue(ExpanderNameProperty, value);

    private static void OnTargetNameChanged(Control control, AvaloniaPropertyChangedEventArgs args)
    {
        control.RemoveHandler(InputElement.KeyDownEvent, OnKeyDown);
        control.RemoveHandler(InputElement.PointerPressedEvent, OnPointerPressed);

        if (!string.IsNullOrWhiteSpace(args.GetNewValue<string?>()))
        {
            control.Focusable = true;
            control.IsTabStop = false;
            control.AddHandler(
                InputElement.KeyDownEvent,
                OnKeyDown,
                RoutingStrategies.Tunnel,
                handledEventsToo: true);
            control.AddHandler(
                InputElement.PointerPressedEvent,
                OnPointerPressed,
                RoutingStrategies.Bubble);
        }
    }

    private static void OnPointerPressed(object? sender, PointerPressedEventArgs args)
    {
        if (sender is Control host
            && args.GetCurrentPoint(host).Properties.IsLeftButtonPressed
            && args.Source is Visual source)
        {
            FocusHostFromBackground(host, source);
        }
    }

    private static void OnKeyDown(object? sender, KeyEventArgs args)
    {
        if (sender is not Control host
            || args.Key != Key.F
            || !args.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            return;
        }

        if (ActivateFilter(host))
        {
            args.Handled = true;
        }
    }

    internal static bool ActivateFilter(Control host)
    {
        string? targetName = GetTargetName(host);
        if (string.IsNullOrWhiteSpace(targetName) || FindNamedControl<Control>(host, targetName) is not Control target)
        {
            return false;
        }

        string? expanderName = GetExpanderName(host);
        if (!string.IsNullOrWhiteSpace(expanderName)
            && FindNamedControl<Expander>(host, expanderName) is Expander expander)
        {
            if (expander.IsExpanded && target.IsKeyboardFocusWithin)
            {
                expander.IsExpanded = false;
                Dispatcher.UIThread.Post(
                    () => host.Focus(),
                    DispatcherPriority.Input);
                return true;
            }

            expander.IsExpanded = true;
        }

        Dispatcher.UIThread.Post(
            () => FocusTarget(target),
            DispatcherPriority.Input);

        return true;
    }

    internal static bool FocusHostFromBackground(Control host, Visual source)
    {
        Visual? current = source;
        while (current is not null && !ReferenceEquals(current, host))
        {
            if (current is InputElement { Focusable: true })
            {
                return false;
            }

            current = current.GetVisualParent();
        }

        if (!ReferenceEquals(current, host))
        {
            return false;
        }

        host.Focus();
        return true;
    }

    private static TControl? FindNamedControl<TControl>(Control host, string name)
        where TControl : Control
    {
        try
        {
            return host.FindControl<TControl>(name);
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static void FocusTarget(Control target)
    {
        if (!target.IsEffectivelyVisible || !target.IsEffectivelyEnabled)
        {
            return;
        }

        target.Focus();
        if (target is TextBox textBox)
        {
            textBox.SelectAll();
        }
    }
}
