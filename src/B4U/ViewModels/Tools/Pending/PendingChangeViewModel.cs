using B4U.Extensions;
using B4U.Models.Swarm;
using B4U.Perforce.Records;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using System;

// PendingChangeStatusInfo is in B4U.Extensions namespace

namespace B4U.ViewModels.Tools.Pending;

/// <summary>
/// Represents a single pending changelist in the Pending tool.
/// Contains changelist metadata, status indicators, and Swarm review info.
/// </summary>
public partial class PendingChangeViewModel : ViewModelBase
{
    public const string DefaultChangeId = "default";

    [Reactive] private string _change = string.Empty;
    [Reactive] private string _description = string.Empty;
    [Reactive] private string _author = string.Empty;
    [Reactive] private string? _selectedFile;
    [Reactive] private bool _isLoading;
    [Reactive] private bool _isSelected = false;
    [Reactive] private string _workspace = string.Empty;

    [Reactive] private bool _hasUnresolved;
    [Reactive] private bool _hasShelved;
    [Reactive] private bool _hasOpened;
    [Reactive] private bool _hasOutOfDate;
    
    // Swarm review status properties
    [Reactive] private SwarmReviewStatus? _swarmReviewStatus;
    [Reactive] private bool _hasSwarmReview;
    [Reactive] private SwarmReviewState _swarmReviewState = SwarmReviewState.None;
    [Reactive] private int _swarmReviewId;
    [Reactive] private int _swarmVotesUp;
    [Reactive] private int _swarmVotesDown;
    [Reactive] private int _swarmCommentsCount;
    [Reactive] private bool _swarmTestsPassing;

    [Reactive] private string _header;

    public ChangeRecord ChangeRecord { get; }
    public bool IsDefaultChangelist => string.Equals(Change, DefaultChangeId, StringComparison.OrdinalIgnoreCase);

    public PendingChangeViewModel(ChangeRecord record)
    {
        ChangeRecord = record;
        Change = record.Change;
        Description = record.Desc;
        Author = record.User;
        Workspace = record.Client;
        
        // Initialize HasShelved from the p4 changes output (Shelved or IsPromoted fields)
        HasShelved = record.HasShelvedFiles;

        Header = BuildHeader(Description);

        // Keep Header in sync with Description changes
        this.WhenAnyValue(x => x.Description)
            .Subscribe(desc => Header = BuildHeader(desc));
    }

    /// <summary>
    /// Applies pre-fetched status info from batched P4 calls.
    /// This is more efficient than InitializeAsync when loading multiple changelists.
    /// Note: HasShelved is set in constructor from ChangeRecord.HasShelvedFiles.
    /// Note: HasOutOfDate is not included here - it's only checked when files are visible (on CL expand).
    /// </summary>
    public void ApplyStatusInfo(PendingChangeStatusInfo statusInfo)
    {
        HasOpened = statusInfo.HasOpened;
        HasUnresolved = statusInfo.HasUnresolved;
    }
    
    /// <summary>
    /// Updates the Swarm review status for this change
    /// </summary>
    public void UpdateSwarmStatus(SwarmReviewStatus? status)
    {
        SwarmReviewStatus = status;
        HasSwarmReview = status != null;
        
        if (status != null)
        {
            SwarmReviewState = status.State;
            SwarmReviewId = status.ReviewId;
            SwarmVotesUp = status.VotesUp;
            SwarmVotesDown = status.VotesDown;
            SwarmCommentsCount = status.CommentsCount;
            SwarmTestsPassing = status.TestsPassing;
        }
        else
        {
            SwarmReviewState = SwarmReviewState.None;
            SwarmReviewId = 0;
            SwarmVotesUp = 0;
            SwarmVotesDown = 0;
            SwarmCommentsCount = 0;
            SwarmTestsPassing = false;
        }
    }

    /// <summary>
    /// Updates this view model from a fresh ChangeRecord.
    /// </summary>
    public void UpdateFrom(ChangeRecord record)
    {
        ChangeRecord.Change = record.Change;
        ChangeRecord.OldChange = record.OldChange;
        ChangeRecord.User = record.User;
        ChangeRecord.Time = record.Time;
        ChangeRecord.Client = record.Client;
        ChangeRecord.Desc = record.Desc;
        ChangeRecord.Shelved = record.Shelved;
        ChangeRecord.IsPromoted = record.IsPromoted;

        Change = record.Change;
        Description = record.Desc;
        Author = record.User;
        Workspace = record.Client;
        HasShelved = record.HasShelvedFiles;
        Header = BuildHeader(Description);
    }

    private static string BuildHeader(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return "(no description)";
        }

        string firstLine = description.Split('\n')[0];
        if (firstLine.Length <= 100)
        {
            return firstLine;
        }

        return firstLine[..100] + "...";
    }
}
