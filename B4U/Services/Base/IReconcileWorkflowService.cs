using System.Collections.Generic;
using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Handles reconcile workflow orchestration.
/// </summary>
public interface IReconcileWorkflowService
{
    /// <summary>
    /// Shows the offline reconcile dialog for workspace-local paths and refreshes affected tools after apply.
    /// </summary>
    Task ShowReconcileDialogAsync(IReadOnlyList<string> localPaths, string? preferredChangeId = null);
}
