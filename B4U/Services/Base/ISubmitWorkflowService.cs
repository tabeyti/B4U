using System.Threading.Tasks;
using B4U.Models;

namespace B4U.Services.Base;

/// <summary>
/// Handles submit workflows for pending changelists.
/// </summary>
public interface ISubmitWorkflowService
{
    /// <summary>
    /// Confirms and submits a numbered pending changelist.
    /// </summary>
    Task<CommandResult> SubmitPendingChangeAsync(string changeId);
}
