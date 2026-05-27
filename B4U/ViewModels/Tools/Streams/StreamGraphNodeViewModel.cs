using B4U.Perforce.Records;

namespace B4U.ViewModels.Tools.Streams;

public sealed class StreamGraphNodeViewModel
{
    public StreamGraphNodeViewModel(StreamRecord stream, double x, double y, bool isContextOnly)
    {
        Stream = stream;
        X = x;
        Y = y;
        IsContextOnly = isContextOnly;
    }

    public StreamRecord Stream { get; }
    public double X { get; }
    public double Y { get; }
    public bool IsContextOnly { get; }
    public double Opacity => IsContextOnly ? 0.6d : 1d;
    public string Path => Stream.Stream;
    public string Name => string.IsNullOrWhiteSpace(Stream.Name) ? Stream.Stream : Stream.Name;
    public string Type => Stream.Type;
    public string Owner => Stream.Owner;
}
