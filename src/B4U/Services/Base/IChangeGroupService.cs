using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models;

namespace B4U.Services.Base;

/// <summary>
/// Service for managing local change groups (assigning/removing pending changelists to/from groups).
/// </summary>
public interface IChangeGroupService
{
    /// <summary>
    /// Assign the provided pending change IDs into the specified local Change Group.
    /// Enforces: same ConnectionKey as current connection and single-membership across groups.
    /// </summary>
    /// <param name="groupId">The ID of the target group</param>
    /// <param name="changeIds">The change IDs to assign</param>
    /// <returns>Result indicating success/failure and any refresh plan</returns>
    Task<CommandResult> AssignChangesToGroupAsync(string groupId, IReadOnlyList<string> changeIds);

    /// <summary>
    /// Remove changes from all groups within the current connection, returning them to ungrouped state.
    /// </summary>
    /// <param name="changeIds">The change IDs to remove from groups</param>
    /// <returns>Result indicating success/failure</returns>
    Task<CommandResult> RemoveChangesFromGroupsAsync(IReadOnlyList<string> changeIds);
}
