using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ReactiveUI;
using System.Linq;

namespace B4U.Behaviors;

/// <summary>
/// Restores Avalonia keyboard focus to a tool view after model-level dock activation.
/// </summary>
public static class ToolActivationFocusBehavior
{
    /// <summary>
    /// Defers focus until overlay visibility and dock activation bindings have been applied.
    /// </summary>
    /// <param name="dockHost">The visual root containing the realized docked tool.</param>
    /// <param name="tool">The activated tool ViewModel.</param>
    public static void RequestFocus(Control dockHost, object tool)
    {
        Dispatcher.UIThread.Post(
            () =>
            {
                if (!TryFocusTool(dockHost, tool))
                {
                    Dispatcher.UIThread.Post(
                        () => TryFocusTool(dockHost, tool),
                        DispatcherPriority.Background);
                }
            },
            DispatcherPriority.Loaded);
    }

    internal static bool TryFocusTool(Control dockHost, object tool)
    {
        Control[] controls = dockHost
            .GetVisualDescendants()
            .OfType<Control>()
            .Where(IsAvailableFocusTarget)
            .ToArray();

        for (int i = 0; i < controls.Length; i++)
        {
            Control candidate = controls[i];
            if (!string.IsNullOrWhiteSpace(FilterShortcutBehavior.GetTargetName(candidate))
                && BelongsToToolView(candidate, dockHost, tool)
                && candidate.Focus())
            {
                return true;
            }
        }

        for (int i = 0; i < controls.Length; i++)
        {
            Control candidate = controls[i];
            if (candidate is IViewFor view
                && ReferenceEquals(view.ViewModel, tool)
                && candidate.Focus())
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsAvailableFocusTarget(Control control) =>
        control.Focusable
        && control.IsEffectivelyVisible
        && control.IsEffectivelyEnabled;

    private static bool BelongsToToolView(Control control, Control dockHost, object tool)
    {
        Visual? current = control;
        while (current is not null)
        {
            if (current is IViewFor view && ReferenceEquals(view.ViewModel, tool))
            {
                return true;
            }

            if (ReferenceEquals(current, dockHost))
            {
                return false;
            }

            current = current.GetVisualParent();
        }

        return false;
    }
}
