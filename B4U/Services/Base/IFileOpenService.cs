using System.Threading.Tasks;
using B4U.Perforce.Records;

namespace B4U.Services.Base;

/// <summary>
/// Handles opening depot and local files in the user's editor.
/// </summary>
public interface IFileOpenService
{
    /// <summary>
    /// Queues opening a depot file from a file record using the progress queue.
    /// </summary>
    /// <param name="fileRecord">The file record to open.</param>
    void QueueDepotFileOpen(FStatRecord? fileRecord);

    /// <summary>
    /// Opens a depot file in the user's default editor using system defaults.
    /// </summary>
    Task OpenFileInEditorAsync(string depotFile, bool isLocal = false);

    /// <summary>
    /// Opens a local workspace file with the system default handler.
    /// </summary>
    Task OpenLocalPathInEditorAsync(string localPath);

    /// <summary>
    /// Opens a local folder in the system file explorer.
    /// </summary>
    Task OpenFolderInExplorerAsync(string localPath);
}
