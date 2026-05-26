using B4U.Perforce.Records;
using System.Collections.Generic;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Input payload for the Tag With Label dialog.
/// </summary>
public sealed class TagWithLabelDialogRequest
{
    public string SourceDescription { get; init; } = string.Empty;
    public IReadOnlyList<string> FileSpecs { get; init; } = [];
    public IReadOnlyList<LabelRecord> Labels { get; init; } = [];
    public IReadOnlyList<LabelTagOperationKind> AllowedOperations { get; init; } = [];
    public LabelTagOperationKind DefaultOperation { get; init; } = LabelTagOperationKind.TagHeadRevisions;
    public string PreviewOutput { get; init; } = string.Empty;
}
