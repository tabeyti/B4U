using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Handles bookmark creation flows with user feedback.
/// </summary>
public interface IBookmarkWorkflowService
{
    /// <summary>
    /// Adds a file bookmark for the specified depot path.
    /// </summary>
    Task AddFileBookmarkAsync(string depotPath);

    /// <summary>
    /// Adds a folder bookmark for the specified depot path.
    /// </summary>
    Task AddFolderBookmarkAsync(string depotPath);

    /// <summary>
    /// Adds a changelist bookmark for the specified change number.
    /// </summary>
    Task AddChangelistBookmarkAsync(string changeNumber);
}
