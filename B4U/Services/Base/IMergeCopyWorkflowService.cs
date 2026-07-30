using System.Threading.Tasks;
using B4U.Models.MergeCopy;

namespace B4U.Services.Base;

/// <summary>
/// Coordinates Merge &amp; Copy tool launches and post-operation navigation.
/// </summary>
public interface IMergeCopyWorkflowService
{
    /// <summary>
    /// Activates the Merge &amp; Copy tool and opens an initialized operation workspace.
    /// </summary>
    Task OpenOperationAsync(MergeCopyLaunchRequest request);

    /// <summary>
    /// Activates the Pending tool and selects the requested changelist.
    /// </summary>
    Task ShowPendingChangelistAsync(string changeId);
}
