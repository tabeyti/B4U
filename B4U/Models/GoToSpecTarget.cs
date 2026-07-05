using System.Collections.Generic;
using B4U.Common;

namespace B4U.Models;

/// <summary>
/// Identifies the Perforce spec type selected in the Go To Spec dialog.
/// </summary>
public enum GoToSpecTargetKind
{
    Changelist,
    Branch,
    Label,
    Workspace,
    User,
    Job,
    Stream
}

/// <summary>
/// Describes one selectable Perforce spec target in the Go To Spec dialog.
/// </summary>
public sealed class GoToSpecTarget
{
    public GoToSpecTarget(GoToSpecTargetKind kind, string displayName, string prompt, string iconKey)
    {
        Kind = kind;
        DisplayName = displayName;
        Prompt = prompt;
        IconKey = iconKey;
    }

    /// <summary>
    /// Gets the target spec kind.
    /// </summary>
    public GoToSpecTargetKind Kind { get; }

    /// <summary>
    /// Gets the target display name.
    /// </summary>
    public string DisplayName { get; }

    /// <summary>
    /// Gets the input prompt for this target.
    /// </summary>
    public string Prompt { get; }

    /// <summary>
    /// Gets the semantic icon key.
    /// </summary>
    public string IconKey { get; }

    /// <summary>
    /// Gets all supported targets in P4V-like order.
    /// </summary>
    public static IReadOnlyList<GoToSpecTarget> Defaults { get; } =
    [
        new(GoToSpecTargetKind.Changelist, "Changelist", "Enter Number", AppIconKeys.EntityCommit),
        new(GoToSpecTargetKind.Branch, "Branch Mapping", "Enter Branch", AppIconKeys.EntityBranch),
        new(GoToSpecTargetKind.Label, "Label", "Enter Label", AppIconKeys.ToolLabels),
        new(GoToSpecTargetKind.Workspace, "Workspace", "Enter Workspace", AppIconKeys.EntityWorkspace),
        new(GoToSpecTargetKind.User, "User", "Enter User", AppIconKeys.EntityAccount),
        new(GoToSpecTargetKind.Job, "Job", "Enter Job", AppIconKeys.ActionSettingsOutline),
        new(GoToSpecTargetKind.Stream, "Stream", "Enter Stream", AppIconKeys.ToolStreams)
    ];
}
