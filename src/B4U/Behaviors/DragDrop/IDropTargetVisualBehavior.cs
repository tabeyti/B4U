using Avalonia;
using Avalonia.Controls;

namespace B4U.Behaviors;

/// <summary>
/// Provides visual feedback for controls registered as drag/drop targets.
/// </summary>
public interface IDropTargetVisualBehavior
{
    /// <summary>
    /// Shows the target's drop-zone visual.
    /// </summary>
    void ShowDropZone();

    /// <summary>
    /// Hides the target's drop-zone visual.
    /// </summary>
    void HideDropZone();

    /// <summary>
    /// Highlights the target's drop-zone visual.
    /// </summary>
    void HighlightDropZone();

    /// <summary>
    /// Removes the highlight from the target's drop-zone visual.
    /// </summary>
    void UnhighlightDropZone();

    /// <summary>
    /// Updates pointer-relative drop feedback for target implementations that support it.
    /// </summary>
    /// <param name="sourceControl">The control reporting the pointer position.</param>
    /// <param name="sourcePosition">Pointer position relative to <paramref name="sourceControl"/>.</param>
    void UpdateDropPosition(Control sourceControl, Point sourcePosition);

    /// <summary>
    /// Resolves the data context that should receive the drop.
    /// </summary>
    /// <param name="sourceControl">The control reporting the pointer position.</param>
    /// <param name="sourcePosition">Pointer position relative to <paramref name="sourceControl"/>.</param>
    /// <returns>The most specific target data context, or <c>null</c> when none is available.</returns>
    object? ResolveDropDataContext(Control sourceControl, Point sourcePosition);
}
