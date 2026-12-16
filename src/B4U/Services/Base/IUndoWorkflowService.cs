using System.Threading.Tasks;
using B4U.Models;
using B4U.Perforce.Records;
using B4U.ViewModels.Tools;

namespace B4U.Services.Base;

/// <summary>
/// Handles undo workflow orchestration.
/// </summary>
public interface IUndoWorkflowService
{
    /// <summary>
    /// Shows the submitted changelist undo dialog and opens undo results into the selected pending changelist.
    /// </summary>
    Task ShowChangeUndoDialogAsync(ChangeRecord sourceChange);

    /// <summary>
    /// Shows the depot file revision undo dialog and opens undo results into the selected pending changelist.
    /// </summary>
    Task ShowFileUndoDialogAsync(FileHistoryRowViewModel sourceFile);
}
