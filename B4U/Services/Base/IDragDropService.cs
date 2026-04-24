using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls;
using B4U.Models;

namespace B4U.Services.Base;

/// <summary>
/// Service interface for handling cross-control drag and drop operations.
/// Provides centralized operation routing and drop target management.
/// </summary>
public interface IDragDropService
{
    /// <summary>
    /// Executes a drag-drop operation by routing it to the appropriate workflow handler.
    /// </summary>
    /// <param name="operation">The drag-drop operation to execute</param>
    /// <returns>Result indicating success/failure and any additional information</returns>
    Task<DragDropResult> ExecuteOperationAsync(DragDropOperation operation);

    /// <summary>
    /// Registers a control as a valid drop target.
    /// </summary>
    /// <param name="control">The control to register</param>
    /// <param name="targetId">Unique identifier for the drop target (e.g., "ShelvedFiles", "OpenedFiles")</param>
    /// <param name="acceptedDataTypes">Types of data this target can accept</param>
    void RegisterDropTarget(Control control, string targetId, Type[] acceptedDataTypes);

    /// <summary>
    /// Unregisters a control as a drop target.
    /// </summary>
    /// <param name="control">The control to unregister</param>
    void UnregisterDropTarget(Control control);

    /// <summary>
    /// Checks if a target control can accept a drag operation from a source control.
    /// </summary>
    /// <param name="sourceId">Source control identifier</param>
    /// <param name="targetId">Target control identifier</param>
    /// <param name="draggedItems">Items being dragged</param>
    /// <returns>True if the drop is valid</returns>
    bool IsValidDropTarget(string sourceId, string targetId, object[] draggedItems);

    /// <summary>
    /// Gets all registered drop targets for adorner rendering.
    /// </summary>
    /// <returns>Dictionary of target ID to control mappings</returns>
    Dictionary<string, Control> GetRegisteredDropTargets();

    /// <summary>
    /// Fired when a drag operation starts across any registered control.
    /// </summary>
    event EventHandler<DragStartedEventArgs>? DragStarted;

    /// <summary>
    /// Fired when a drag operation ends across any registered control.
    /// </summary>
    event EventHandler<DragEndedEventArgs>? DragEnded;

    /// <summary>
    /// Notifies that a drag operation has started.
    /// </summary>
    void NotifyDragStarted(Control sourceControl, string sourceId, object[] draggedItems);

    /// <summary>
    /// Notifies that a drag operation has ended.
    /// </summary>
    void NotifyDragEnded(Control sourceControl, string sourceId, bool success, Control? targetControl = null, string? targetId = null);

    /// <summary>
    /// Notifies all drop targets to show/hide their drop zone indicators.
    /// </summary>
    void UpdateDropZoneVisibility(string sourceId, object[] draggedItems, bool showDropZones);

    /// <summary>
    /// Highlights a specific drop target when dragged item is hovering over it.
    /// </summary>
    void HighlightDropTarget(string targetId, bool highlight);
}
