using System.Collections.Generic;
using B4U.Models.Streams;
using B4U.Perforce.Records;

namespace B4U.Services.Base;

public interface IStreamGraphLayoutService
{
    IReadOnlyDictionary<string, StreamGraphLayoutPosition> ComputeLayout(
        IReadOnlyList<StreamRecord> streams,
        string? focusStream = null);

    IReadOnlyList<StreamGraphEdge> BuildEdges(IReadOnlyList<StreamRecord> streams);
}
