using System.Collections.Generic;
using Avalonia;
using B4U.Common;
using B4U.Perforce.Records;
using B4U.ViewModels;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Tools.Streams;

public enum StreamGraphConnectorFlow
{
    Input,
    Output
}

public sealed partial class StreamGraphConnectorViewModel : ViewModelBase
{
    public StreamGraphConnectorViewModel(StreamGraphNodeViewModel node, StreamGraphConnectorFlow flow)
    {
        Node = node;
        Flow = flow;
    }

    public StreamGraphNodeViewModel Node { get; }
    public StreamGraphConnectorFlow Flow { get; }

    [Reactive] private Point _anchor;
    [Reactive] private bool _isConnected;
}

public sealed partial class StreamGraphNodeViewModel : ViewModelBase
{
    public const double NodeWidth = 248;
    public const double NodeHeight = 126;

    public StreamGraphNodeViewModel(StreamRecord stream, double x, double y, int depth, int band, bool isContextOnly)
    {
        Stream = stream;
        Location = new Point(x, y);
        Depth = depth;
        Band = band;
        IsContextOnly = isContextOnly;
        InputConnector = new StreamGraphConnectorViewModel(this, StreamGraphConnectorFlow.Input);
        OutputConnector = new StreamGraphConnectorViewModel(this, StreamGraphConnectorFlow.Output);
        Inputs = [InputConnector];
        Outputs = [OutputConnector];
    }

    public StreamRecord Stream { get; }
    public int Depth { get; }
    public int Band { get; }
    public bool IsContextOnly { get; }
    public StreamGraphConnectorViewModel InputConnector { get; }
    public StreamGraphConnectorViewModel OutputConnector { get; }
    public IReadOnlyList<StreamGraphConnectorViewModel> Inputs { get; }
    public IReadOnlyList<StreamGraphConnectorViewModel> Outputs { get; }

    [Reactive] private Point _location;
    [Reactive] private bool _isSelected;
    [Reactive] private double _opacity = 1d;
    [Reactive] private bool _isVisible = true;
    [Reactive] private double _width = NodeWidth;

    public string Path => Stream.Stream;
    public string Name => string.IsNullOrWhiteSpace(Stream.Name) ? Stream.Stream : Stream.Name;
    public string Type => Stream.Type;
    public string Owner => Stream.Owner;
    public string Parent => string.IsNullOrWhiteSpace(Stream.Parent) ? "none" : Stream.Parent;
    public string ParentView => string.IsNullOrWhiteSpace(Stream.ParentView) ? "inherit" : Stream.ParentView;
    public bool IsCurrentWorkspaceStream => Stream.IsCurrentWorkspaceStream;
    public bool IsMainline => Type.Contains("mainline", System.StringComparison.OrdinalIgnoreCase);
    public bool IsSparse => Type.Contains("sparse", System.StringComparison.OrdinalIgnoreCase);
    public bool IsRelease => !IsSparse && Type.Contains("release", System.StringComparison.OrdinalIgnoreCase);
    public bool IsDevelopment => !IsSparse && Type.Contains("development", System.StringComparison.OrdinalIgnoreCase);
    public bool IsTask => Type.Contains("task", System.StringComparison.OrdinalIgnoreCase);
    public bool IsVirtual => Type.Contains("virtual", System.StringComparison.OrdinalIgnoreCase);
    public bool IsUserStream => Type.Contains("user", System.StringComparison.OrdinalIgnoreCase);
    public string ContextLabel => IsContextOnly ? "context" : string.Empty;
    public string StreamTypeIconKey => GetStreamTypeIconKey(Type);

    private static string GetStreamTypeIconKey(string streamType)
    {
        if (streamType.Contains("mainline", System.StringComparison.OrdinalIgnoreCase))
        {
            return AppIconKeys.StreamTypeMainline;
        }

        if (streamType.Contains("task", System.StringComparison.OrdinalIgnoreCase))
        {
            return AppIconKeys.StreamTypeTask;
        }

        if (streamType.Contains("virtual", System.StringComparison.OrdinalIgnoreCase))
        {
            return AppIconKeys.StreamTypeVirtual;
        }

        if (streamType.Contains("user", System.StringComparison.OrdinalIgnoreCase))
        {
            return AppIconKeys.StreamTypeUser;
        }

        if (streamType.Contains("sparse", System.StringComparison.OrdinalIgnoreCase))
        {
            return AppIconKeys.StreamTypeSparse;
        }

        if (streamType.Contains("release", System.StringComparison.OrdinalIgnoreCase))
        {
            return AppIconKeys.StreamTypeRelease;
        }

        if (streamType.Contains("development", System.StringComparison.OrdinalIgnoreCase))
        {
            return AppIconKeys.StreamTypeDevelopment;
        }

        return AppIconKeys.ToolStreams;
    }
}
