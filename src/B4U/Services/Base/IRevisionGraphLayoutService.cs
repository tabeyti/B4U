using System.Collections.Generic;
using B4U.Models.RevisionGraph;

namespace B4U.Services.Base;

/// <summary>
/// Computes deterministic node coordinates for revision graph rendering.
/// </summary>
public interface IRevisionGraphLayoutService
{
    /// <summary>
    /// Returns per-node coordinates for the provided graph.
    /// </summary>
    IReadOnlyDictionary<RevisionGraphNodeId, RevisionGraphLayoutPosition> ComputeLayout(RevisionGraph graph);
}
