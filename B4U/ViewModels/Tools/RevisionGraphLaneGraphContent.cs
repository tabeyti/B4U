using Avalonia.Media;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Content displayed for a revision graph lane.
/// </summary>
public sealed record RevisionGraphLaneContent(string Title, IBrush Brush);

/// <summary>
/// Content displayed for a revision graph node in the lane graph.
/// </summary>
public sealed record RevisionGraphNodeContent(
    RevisionGraphNodeViewModel Node,
    string Label,
    IBrush Brush,
    string ToolTipText);
