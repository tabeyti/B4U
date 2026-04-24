using System;
using Avalonia.Controls;

namespace B4U.Models;

/// <summary>
/// Represents a drag-drop operation between controls.
/// </summary>
public class DragDropOperation
{
    /// <summary>
    /// Unique identifier of the source control (e.g., "ShelvedFiles", "OpenedFiles").
    /// </summary>
    public string SourceId { get; init; } = string.Empty;

    /// <summary>
    /// Unique identifier of the target control.
    /// </summary>
    public string TargetId { get; init; } = string.Empty;

    /// <summary>
    /// The items being dragged.
    /// </summary>
    public object[] DraggedItems { get; init; } = Array.Empty<object>();

    /// <summary>
    /// The source control instance.
    /// </summary>
    public Control SourceControl { get; init; } = null!;

    /// <summary>
    /// The target control instance.
    /// </summary>
    public Control TargetControl { get; init; } = null!;

    /// <summary>
    /// DataContext of the source control (usually the ViewModel).
    /// </summary>
    public object? SourceDataContext { get; init; }

    /// <summary>
    /// DataContext of the target control (usually the ViewModel).
    /// </summary>
    public object? TargetDataContext { get; init; }

    /// <summary>
    /// The type of operation being performed.
    /// </summary>
    public DragDropOperationType OperationType { get; init; } = DragDropOperationType.Move;

    /// <summary>
    /// Index where items should be inserted in the target (for reordering within same control).
    /// </summary>
    public int? TargetIndex { get; init; }
}

/// <summary>
/// Result of a drag-drop operation.
/// </summary>
public class DragDropResult
{
    /// <summary>
    /// Whether the operation was successful.
    /// </summary>
    public bool Success { get; init; }

    /// <summary>
    /// Error message if the operation failed.
    /// </summary>
    public string? ErrorMessage { get; init; }

    /// <summary>
    /// Additional data returned from the operation.
    /// </summary>
    public object? Data { get; init; }

    public static DragDropResult Successful(object? data = null) => new() { Success = true, Data = data };
    public static DragDropResult Failed(string errorMessage) => new() { Success = false, ErrorMessage = errorMessage };
}

/// <summary>
/// Type of drag-drop operation.
/// </summary>
public enum DragDropOperationType
{
    /// <summary>
    /// Move items from source to target (removes from source).
    /// </summary>
    Move,

    /// <summary>
    /// Copy items from source to target (keeps in source).
    /// </summary>
    Copy,

    /// <summary>
    /// Reorder items within the same control.
    /// </summary>
    Reorder
}

/// <summary>
/// Information about a registered drop target.
/// </summary>
public class DropTargetInfo
{
    /// <summary>
    /// The control that can receive drops.
    /// </summary>
    public Control Control { get; init; } = null!;

    /// <summary>
    /// Unique identifier for this drop target.
    /// </summary>
    public string TargetId { get; init; } = string.Empty;

    /// <summary>
    /// Types of data this target can accept.
    /// </summary>
    public Type[] AcceptedDataTypes { get; init; } = Array.Empty<Type>();
}

/// <summary>
/// Event args for drag started event.
/// </summary>
public class DragStartedEventArgs : EventArgs
{
    /// <summary>
    /// The source control where the drag started.
    /// </summary>
    public Control SourceControl { get; init; } = null!;

    /// <summary>
    /// Identifier of the source control.
    /// </summary>
    public string SourceId { get; init; } = string.Empty;

    /// <summary>
    /// Items being dragged.
    /// </summary>
    public object[] DraggedItems { get; init; } = Array.Empty<object>();
}

/// <summary>
/// Event args for drag ended event.
/// </summary>
public class DragEndedEventArgs : EventArgs
{
    /// <summary>
    /// The source control where the drag started.
    /// </summary>
    public Control SourceControl { get; init; } = null!;

    /// <summary>
    /// Identifier of the source control.
    /// </summary>
    public string SourceId { get; init; } = string.Empty;

    /// <summary>
    /// Whether the drag operation was completed successfully.
    /// </summary>
    public bool Success { get; init; }

    /// <summary>
    /// The target control if the drop was successful.
    /// </summary>
    public Control? TargetControl { get; init; }

    /// <summary>
    /// Identifier of the target control if the drop was successful.
    /// </summary>
    public string? TargetId { get; init; }
}
