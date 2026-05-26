using B4U.Perforce.Records;
using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Handles label creation, editing, cloning, and deletion workflows.
/// </summary>
public interface ILabelWorkflowService
{
    /// <summary>
    /// Opens the create label flow.
    /// </summary>
    Task<bool> CreateLabelAsync();

    /// <summary>
    /// Opens the edit label flow for an existing label.
    /// </summary>
    Task<bool> EditLabelAsync(string labelName);

    /// <summary>
    /// Opens the clone label flow for an existing label.
    /// </summary>
    Task<bool> CloneLabelAsync(string labelName);

    /// <summary>
    /// Deletes the specified label after confirmation.
    /// </summary>
    Task<bool> DeleteLabelAsync(LabelRecord label);
}
