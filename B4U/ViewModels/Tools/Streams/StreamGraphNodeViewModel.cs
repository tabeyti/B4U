using B4U.Perforce.Records;

namespace B4U.ViewModels.Tools.Streams;

public sealed class StreamGraphNodeViewModel
{
    public StreamGraphNodeViewModel(StreamRecord stream, double x, double y)
    {
        Stream = stream;
        X = x;
        Y = y;
    }

    public StreamRecord Stream { get; }
    public double X { get; }
    public double Y { get; }
    public string Path => Stream.Stream;
    public string Name => string.IsNullOrWhiteSpace(Stream.Name) ? Stream.Stream : Stream.Name;
    public string Type => Stream.Type;
    public string Owner => Stream.Owner;
}
