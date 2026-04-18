using B4U.Models;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Tools;

/// <summary>
/// UI wrapper for a single resolve item.
/// </summary>
public partial class ResolveItemViewModel : ViewModelBase
{
    [Reactive] private bool _isResolved;
    [Reactive] private bool _isSelected;
    [Reactive] private string _statusText = "Pending";

    public ResolveItemViewModel(ResolveItem model)
    {
        Model = model;
    }

    public ResolveItem Model { get; }
    public string DepotFile => Model.DepotFile;
    public string ClientFile => Model.ClientFile;
    public string LocalPath => Model.LocalPath;
    public string ChangeId => Model.ChangeId;
    public string Action => Model.Action;
    public string FileType => Model.FileType;
    public string BaseSpec => Model.BaseSpec;
    public string TheirsSpec => Model.TheirsSpec;
    public int BaseRevision => Model.BaseRevision;
    public int HeadRevision => Model.HeadRevision;
    public bool IsContentResolve => Model.IsContentResolve;
    public string RawPreviewText => Model.RawPreviewText;
    public string RawBaseText => Model.RawBaseText;

    // Diff chunk properties
    public int DiffChunksYours => Model.DiffChunksYours;
    public int DiffChunksTheirs => Model.DiffChunksTheirs;
    public int DiffChunksBoth => Model.DiffChunksBoth;
    public int DiffChunksConflicting => Model.DiffChunksConflicting;
    public bool HasConflicts => Model.HasConflicts;
    public int TotalDiffChunks => Model.TotalDiffChunks;
    public string DiffChunkSummary => Model.DiffChunkSummary;
    
    /// <summary>
    /// Display-friendly resolve type (content, branch, delete, etc.)
    /// </summary>
    public string ResolveType => IsContentResolve ? "content" : "other";
}
