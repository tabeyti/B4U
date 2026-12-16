using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services.Workflows;

/// <summary>
/// Coordinates pending-file commands that need UI prompting before dispatching to file operations.
/// </summary>
public class PendingFileWorkflowService : IPendingFileWorkflowService
{
    private readonly ILogger _logger;
    private readonly IFileOperationService _fileOperationService;
    private readonly IPendingChangelistPicker _pendingChangelistPicker;

    /// <summary>
    /// Initializes a new instance of the <see cref="PendingFileWorkflowService"/> class.
    /// </summary>
    public PendingFileWorkflowService(
        ILogger logger,
        IFileOperationService fileOperationService,
        IPendingChangelistPicker pendingChangelistPicker)
    {
        _logger = logger;
        _fileOperationService = fileOperationService;
        _pendingChangelistPicker = pendingChangelistPicker;
    }

    /// <inheritdoc />
    public async Task<CommandResult> ShelveFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null)
    {
        if (depotFiles == null || depotFiles.Count == 0)
        {
            return new CommandResult
            {
                Success = false,
                Message = "No files provided"
            };
        }

        string? resolvedChangeId = changeId;
        if (string.IsNullOrWhiteSpace(resolvedChangeId))
        {
            resolvedChangeId = await _pendingChangelistPicker.PickAsync(
                "Shelve Into Changelist",
                "Shelve",
                GetSelectedPendingChangeId());

            if (string.IsNullOrWhiteSpace(resolvedChangeId))
            {
                return new CommandResult
                {
                    Success = false,
                    Message = "Shelve cancelled"
                };
            }
        }

        IReadOnlyList<string> safeDepotFiles = depotFiles ?? [];
        _logger.Debug("Shelving {Count} file(s) into CL {ChangeId}", depotFiles?.Count ?? 0, resolvedChangeId);
        return await _fileOperationService.ShelveFilesAsync(safeDepotFiles, resolvedChangeId);
    }

    /// <inheritdoc />
    public async Task<CommandResult> UnshelveFilesAsync(IReadOnlyList<string> depotFiles, string? sourceChangeId = null, string? targetChangeId = null)
    {
        if (depotFiles == null || depotFiles.Count == 0)
        {
            return new CommandResult
            {
                Success = false,
                Message = "No files provided"
            };
        }

        string? currentChangeId = GetSelectedPendingChangeId();
        string? resolvedSourceChangeId = sourceChangeId ?? currentChangeId;
        string? resolvedTargetChangeId = targetChangeId;

        if (string.IsNullOrWhiteSpace(resolvedTargetChangeId))
        {
            resolvedTargetChangeId = await _pendingChangelistPicker.PickAsync(
                "Unshelve Into Changelist",
                "Unshelve",
                currentChangeId ?? resolvedSourceChangeId);

            if (string.IsNullOrWhiteSpace(resolvedTargetChangeId))
            {
                return new CommandResult
                {
                    Success = false,
                    Message = "Unshelve cancelled"
                };
            }
        }

        if (string.IsNullOrWhiteSpace(resolvedSourceChangeId))
        {
            return new CommandResult
            {
                Success = false,
                Message = "Select a pending changelist to unshelve from."
            };
        }

        _logger.Debug(
            "Unshelving {Count} file(s) from CL {SourceChangeId} to CL {TargetChangeId}",
            depotFiles?.Count ?? 0,
            resolvedSourceChangeId,
            resolvedTargetChangeId);

        IReadOnlyList<string> safeDepotFiles = depotFiles ?? [];
        string safeSourceChangeId = resolvedSourceChangeId ?? string.Empty;
        string safeTargetChangeId = resolvedTargetChangeId ?? string.Empty;
        return await _fileOperationService.UnshelveFilesAsync(
            safeDepotFiles,
            safeSourceChangeId,
            safeTargetChangeId);
    }

    /// <inheritdoc />
    public Task<CommandResult> RevertFilesAsync(IReadOnlyList<string> depotFiles) =>
        depotFiles == null || depotFiles.Count == 0
            ? Task.FromResult(new CommandResult { Success = false, Message = "No files provided" })
            : _fileOperationService.RevertFilesAsync(depotFiles);

    /// <inheritdoc />
    public Task<CommandResult> CheckoutFilesAsync(IReadOnlyList<string> depotPaths, string? changeId = null) =>
        depotPaths == null || depotPaths.Count == 0
            ? Task.FromResult(new CommandResult { Success = false, Message = "No files provided" })
            : _fileOperationService.CheckoutFilesAsync(depotPaths, changeId);

    /// <inheritdoc />
    public Task<CommandResult> MarkForAddAsync(IReadOnlyList<string> localPaths, string? changeId = null) =>
        localPaths == null || localPaths.Count == 0
            ? Task.FromResult(new CommandResult { Success = false, Message = "No files provided" })
            : _fileOperationService.MarkForAddAsync(localPaths, changeId);

    /// <inheritdoc />
    public Task<CommandResult> MarkForDeleteAsync(IReadOnlyList<string> depotPaths, string? changeId = null) =>
        depotPaths == null || depotPaths.Count == 0
            ? Task.FromResult(new CommandResult { Success = false, Message = "No files provided" })
            : _fileOperationService.MarkForDeleteAsync(depotPaths, changeId);

    /// <inheritdoc />
    public Task<CommandResult> DeleteShelvedFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null) =>
        depotFiles == null || depotFiles.Count == 0
            ? Task.FromResult(new CommandResult { Success = false, Message = "No files provided" })
            : _fileOperationService.DeleteShelvedFilesAsync(depotFiles, changeId);

    /// <inheritdoc />
    public string? GetSelectedPendingChangeId() =>
        _fileOperationService.GetSelectedPendingChangeId();
}
