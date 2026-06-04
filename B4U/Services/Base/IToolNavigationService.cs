using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Perforce.Records;
using B4U.Perforce.Models;

namespace B4U.Services.Base;

/// <summary>
/// Orchestrates navigation and tool activation flows.
/// </summary>
public interface IToolNavigationService
{
    /// <summary>
    /// Activates the Navigator tool and navigates to the specified depot file.
    /// </summary>
    Task ShowInNavigatorAsync(string depotFile);

    /// <summary>
    /// Activates the History tool and loads change history for the specified depot file.
    /// </summary>
    Task ShowInHistoryAsync(string depotFile);

    /// <summary>
    /// Activates the Revision Graph tool and loads integration history for the specified depot file.
    /// </summary>
    Task ShowInRevisionGraphAsync(string depotFile);

    /// <summary>
    /// Activates the History tool and loads submitted change history for the specified user.
    /// </summary>
    Task ShowUserInHistoryAsync(string user);

    /// <summary>
    /// Activates the Workspace tool and loads workspaces for the specified user.
    /// </summary>
    Task ShowUserInWorkspacesAsync(string user);

    /// <summary>
    /// Activates the Users tool and filters to the specified user.
    /// </summary>
    Task ShowUserInUsersAsync(string user);

    /// <summary>
    /// Shows workspace details in read-only mode for the specified workspace.
    /// </summary>
    Task ShowWorkspaceDetailsAsync(string workspace);

    /// <summary>
    /// Opens the Submitted Change view and loads the specified change number.
    /// </summary>
    Task OpenSubmittedChangeAsync(string changeNumber, bool bindToSingleInstance = false);

    /// <summary>
    /// Opens the Submitted Change view from a change record.
    /// </summary>
    Task OpenSubmittedChangeAsync(ChangeRecord changeRecord, bool bindToSingleInstance = false);

    /// <summary>
    /// Opens the Submitted Change view from a numeric change identifier.
    /// </summary>
    Task OpenSubmittedChangeByIdAsync(long changeId);

    /// <summary>
    /// Opens the blame tool for a specific file or changelist request.
    /// </summary>
    Task ShowBlameAsync(BlameRequest request);

    /// <summary>
    /// Opens the selected depot file in Swarm's file browser.
    /// </summary>
    Task ShowInSwarmAsync(string depotPath);

    /// <summary>
    /// Opens a Swarm review in the Code Review tool.
    /// </summary>
    Task OpenReviewAsync(int reviewId);
}
