using B4U.ViewModels.Dialogs;
using System.Collections.Generic;

namespace B4U.Services.Workflows;

/// <summary>
/// Normalized source payload for a tag-with-label workflow launch.
/// </summary>
public sealed class LabelTagSource
{
    public string SourceDescription { get; init; } = string.Empty;
    public IReadOnlyList<string> FileSpecs { get; init; } = [];
    public IReadOnlyList<LabelTagOperationKind> AllowedOperations { get; init; } = [];
    public LabelTagOperationKind DefaultOperation { get; init; } = LabelTagOperationKind.TagHeadRevisions;
}
