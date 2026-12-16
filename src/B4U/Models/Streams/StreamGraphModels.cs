namespace B4U.Models.Streams;

public readonly record struct StreamGraphLayoutPosition(double X, double Y, int Depth, int Band);

public readonly record struct StreamGraphEdge(string ParentStream, string ChildStream);
