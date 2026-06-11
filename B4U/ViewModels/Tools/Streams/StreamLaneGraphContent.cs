using Avalonia.Media;

namespace B4U.ViewModels.Tools.Streams;

/// <summary>
/// Content displayed for a stream graph lane.
/// </summary>
public sealed record StreamLaneGraphLaneContent(string Title, IBrush Brush);

/// <summary>
/// Content displayed for a stream graph node in the lane graph.
/// </summary>
public sealed record StreamLaneGraphNodeContent(
    StreamGraphNodeViewModel Node,
    string Label,
    string Type,
    IBrush Brush,
    double Opacity,
    bool IsCurrentWorkspaceStream,
    bool IsContextOnly,
    string ToolTipText);
