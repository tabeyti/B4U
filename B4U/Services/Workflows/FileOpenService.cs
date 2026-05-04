using System;
using System.IO;
using System.Threading.Tasks;
using B4U.Core.Common;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels;
using Serilog;

namespace B4U.Services.Workflows;

/// <summary>
/// Handles depot and local file open flows.
/// </summary>
public class FileOpenService : IFileOpenService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly INotificationService _notificationService;
    private readonly ProgressQueueViewModel _progressQueue;

    /// <summary>
    /// Initializes a new instance of the <see cref="FileOpenService"/> class.
    /// </summary>
    public FileOpenService(
        ILogger logger,
        PerforceService perforceService,
        INotificationService notificationService,
        ProgressQueueViewModel progressQueue)
    {
        _logger = logger;
        _perforceService = perforceService;
        _notificationService = notificationService;
        _progressQueue = progressQueue;
    }

    /// <inheritdoc />
    public void QueueDepotFileOpen(FStatRecord? fileRecord)
    {
        if (fileRecord == null)
        {
            return;
        }

        _progressQueue.EnqueueProgressItem(fileRecord, async (fr, pvm) =>
        {
            string tempPath = Path.Combine(Path.GetTempPath(), Path.GetFileName(fr.Path));
            try
            {
                await _perforceService.PrintAsync(fr.Path, tempPath, pvm.TransferProgress, fr.FileSize, pvm.CancellationToken);
                Util.OpenFile(tempPath);
                await _notificationService.NotifySuccess(string.Empty, $"Opened {fr.Path}");
            }
            catch (TaskCanceledException)
            {
            }
            catch (Exception ex)
            {
                await _notificationService.NotifyError(ex, "Failed to download and open file");
            }
        },
        title: $"Opening {Path.GetFileName(fileRecord.Path)}",
        details: fileRecord.Path);
    }

    /// <inheritdoc />
    public async Task OpenFileInEditorAsync(string depotFile, bool isLocal = false)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            await _notificationService.NotifyWarning("No file specified", "Open File");
            return;
        }

        try
        {
            string fileToOpen;

            if (isLocal)
            {
                var fstatResults = await _perforceService.FstatAsync(depotFile);
                if (fstatResults.Count == 0 || string.IsNullOrWhiteSpace(fstatResults[0].Path))
                {
                    await _notificationService.NotifyError("Could not resolve local file path", "Open File");
                    return;
                }

                fileToOpen = fstatResults[0].Path!;
            }
            else
            {
                string tempPath = Path.Combine(Path.GetTempPath(), Path.GetFileName(depotFile));
                var fstatResults = await _perforceService.FstatAsync(depotFile);
                long fileSize = fstatResults.Count > 0 ? fstatResults[0].FileSize : 0;

                await _perforceService.PrintAsync(depotFile, tempPath, null, fileSize);
                fileToOpen = tempPath;
            }

            Util.OpenFile(fileToOpen);
            await _notificationService.NotifySuccess(string.Empty, $"Opened {Path.GetFileName(depotFile)}");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to open file {DepotFile}", depotFile);
            await _notificationService.NotifyError(ex, "Failed to open file");
        }
    }

    /// <inheritdoc />
    public async Task OpenLocalPathInEditorAsync(string localPath)
    {
        if (string.IsNullOrWhiteSpace(localPath))
        {
            await _notificationService.NotifyWarning("No local file specified", "Open File");
            return;
        }

        try
        {
            if (!File.Exists(localPath))
            {
                await _notificationService.NotifyWarning($"Could not find file: {localPath}", "Open File");
                return;
            }

            Util.OpenFile(localPath);
            await _notificationService.NotifySuccess(string.Empty, $"Opened {Path.GetFileName(localPath)}");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to open local file {LocalPath}", localPath);
            await _notificationService.NotifyError(ex, "Failed to open file");
        }
    }

    /// <inheritdoc />
    public async Task OpenFolderInExplorerAsync(string localPath)
    {
        if (string.IsNullOrWhiteSpace(localPath))
        {
            await _notificationService.NotifyWarning("No folder specified", "Open Folder");
            return;
        }

        try
        {
            if (!Directory.Exists(localPath))
            {
                await _notificationService.NotifyWarning($"Could not find folder: {localPath}", "Open Folder");
                return;
            }

            Util.OpenFolder(localPath);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to open folder {LocalPath}", localPath);
            await _notificationService.NotifyError(ex, "Failed to open folder");
        }
    }
}
