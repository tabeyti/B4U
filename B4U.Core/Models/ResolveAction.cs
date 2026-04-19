namespace B4U.Core.Models;

/// <summary>
/// Supported built-in Perforce resolve strategies for batch (non-interactive) operations.
/// These map directly to p4 resolve command-line flags.
/// </summary>
/// <remarks>
/// Note: "Accept Edit" (ae) is NOT included here because it's only valid within
/// an interactive resolve session, not as a command-line flag. For external merge
/// tool workflows, use <see cref="B4U.Perforce.InteractiveResolveSession"/> which
/// handles the interactive 'ae' command via STDIN.
/// </remarks>
public enum ResolveAction
{
    /// <summary>Safe resolve (-as): Skip files needing merge; accept non-conflicting changes.</summary>
    Safe,
    /// <summary>Auto merge (-am): Merge automatically; skip files with conflicts.</summary>
    Auto,
    /// <summary>Force merge (-af): Merge with conflict markers even if conflicts exist.</summary>
    ForceMerge,
    /// <summary>Accept yours (-ay): Keep workspace version, ignore depot changes.</summary>
    AcceptYours,
    /// <summary>Accept theirs (-at): Overwrite workspace with depot version.</summary>
    AcceptTheirs
}
