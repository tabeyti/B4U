using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Pending;
using Serilog;

namespace B4U.Services.Tools;

/// <summary>
/// Service for coordinating diff operations between files.
/// </summary>
public class DiffCoordinatorService : IDiffCoordinatorService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly INotificationService _notificationService;
    private readonly IExternalDiffService _externalDiffService;
    private readonly IDiffToolProvider _diffToolProvider;
    private readonly Func<PendingViewModel?> _pendingViewModelAccessor;

    public DiffCoordinatorService(
        ILogger logger,
        PerforceService perforceService,
        INotificationService notificationService,
        IExternalDiffService externalDiffService,
        IDiffToolProvider diffToolProvider,
        Func<PendingViewModel?> pendingViewModelAccessor)
    {
        _logger = logger;
        _perforceService = perforceService;
        _notificationService = notificationService;
        _externalDiffService = externalDiffService;
        _diffToolProvider = diffToolProvider;
        _pendingViewModelAccessor = pendingViewModelAccessor;
    }

    /// <inheritdoc />
    public async Task ShowDiffRequestAsync(DiffRequest request, bool usePreviewTab = false)
    {
        try
        {
            if (await TryLaunchExternalDiffRequestAsync(request))
            {
                return;
            }

            await ShowRequestAsync(request, usePreviewTab);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to route diff request of type {RequestType} for {DepotFile}", request.Type, request.DepotFile);
            await _notificationService.NotifyError(ex, "Diff failed");
        }
    }

    /// <inheritdoc />
    public async Task DiffOpenedFileAgainstShelvedAsync(string depotFile, bool openInNewWindow = false)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            await _notificationService.NotifyWarning("No file specified", "Diff against shelved");
            return;
        }

        string? selectedChangeId = _pendingViewModelAccessor()?.SelectedChange?.Change;
        if (string.IsNullOrWhiteSpace(selectedChangeId)
            || string.Equals(selectedChangeId, "default", StringComparison.OrdinalIgnoreCase))
        {
            await _notificationService.NotifyWarning("Select a numbered pending changelist first.", "Diff against shelved");
            return;
        }

        try
        {
            IReadOnlyList<FilesFileRecord> shelvedFiles = await _perforceService.FilesShelvedInChangeAsync(selectedChangeId);
            bool hasShelvedVersion = shelvedFiles.Any(sf =>
                string.Equals(sf.DepotFile, depotFile, StringComparison.OrdinalIgnoreCase));

            if (!hasShelvedVersion)
            {
                await _notificationService.NotifyWarning(
                    $"No shelved version found for {depotFile} in CL {selectedChangeId}.",
                    "Diff against shelved");
                return;
            }

            string shelvedSpec = $"{depotFile}@={selectedChangeId}";
            if (await TryLaunchExternalWorkspaceDiffAsync(shelvedSpec))
            {
                return;
            }

            string description = $"{FormatSpecForHeader(shelvedSpec)} vs workspace";
            await ShowRequestAsync(DiffRequest.ForWorkspaceSpec(shelvedSpec, description), usePreviewTab: false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed diff against shelved for {DepotFile} in CL {ChangeId}", depotFile, selectedChangeId);
            await _notificationService.NotifyError(ex, "Diff against shelved failed");
        }
    }

    /// <inheritdoc />
    public async Task DiffShelvedFileAgainstWorkspaceAsync(string depotFile, bool openInNewWindow = false)
    {
        await DiffOpenedFileAgainstShelvedAsync(depotFile, openInNewWindow);
    }

    /// <inheritdoc />
    public async Task DiffShelvedFileAgainstHaveRevisionAsync(string depotFile, bool openInNewWindow = false)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            await _notificationService.NotifyWarning("No file specified", "Diff against have revision");
            return;
        }

        string? selectedChangeId = _pendingViewModelAccessor()?.SelectedChange?.Change;
        if (string.IsNullOrWhiteSpace(selectedChangeId)
            || string.Equals(selectedChangeId, "default", StringComparison.OrdinalIgnoreCase))
        {
            await _notificationService.NotifyWarning("Select a numbered pending changelist first.", "Diff against have revision");
            return;
        }

        try
        {
            (string? haveSpec, _, string? shelvedSpec) = await GetShelvedComparisonSpecsAsync(depotFile, selectedChangeId);
            if (string.IsNullOrWhiteSpace(haveSpec) || string.IsNullOrWhiteSpace(shelvedSpec))
            {
                await _notificationService.NotifyWarning(
                    $"No have/base revision is available for {depotFile}.",
                    "Diff against have revision");
                return;
            }

            if (await TryLaunchExternalDepotDiffAsync(haveSpec!, shelvedSpec!))
            {
                return;
            }

            string description = $"{FormatSpecForHeader(haveSpec!)} vs {FormatSpecForHeader(shelvedSpec!)}";
            await ShowRequestAsync(DiffRequest.ForExplicitDiff(haveSpec!, shelvedSpec!, description), usePreviewTab: false);
        }
        catch (Exception ex)
        {
            _logger.Error(
                ex,
                "Failed diff against have revision for {DepotFile} in CL {ChangeId}",
                depotFile,
                selectedChangeId);
            await _notificationService.NotifyError(ex, "Diff against have revision failed");
        }
    }

    /// <inheritdoc />
    public async Task DiffShelvedFileAgainstHeadRevisionAsync(string depotFile, bool openInNewWindow = false)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            await _notificationService.NotifyWarning("No file specified", "Diff against latest revision");
            return;
        }

        string? selectedChangeId = _pendingViewModelAccessor()?.SelectedChange?.Change;
        if (string.IsNullOrWhiteSpace(selectedChangeId)
            || string.Equals(selectedChangeId, "default", StringComparison.OrdinalIgnoreCase))
        {
            await _notificationService.NotifyWarning("Select a numbered pending changelist first.", "Diff against latest revision");
            return;
        }

        try
        {
            (_, string? headSpec, string? shelvedSpec) = await GetShelvedComparisonSpecsAsync(depotFile, selectedChangeId);
            if (string.IsNullOrWhiteSpace(headSpec) || string.IsNullOrWhiteSpace(shelvedSpec))
            {
                await _notificationService.NotifyWarning(
                    $"No latest/head revision is available for {depotFile}.",
                    "Diff against latest revision");
                return;
            }

            if (await TryLaunchExternalDepotDiffAsync(headSpec!, shelvedSpec!))
            {
                return;
            }

            string description = $"{FormatSpecForHeader(headSpec!)} vs {FormatSpecForHeader(shelvedSpec!)}";
            await ShowRequestAsync(DiffRequest.ForExplicitDiff(headSpec!, shelvedSpec!, description), usePreviewTab: false);
        }
        catch (Exception ex)
        {
            _logger.Error(
                ex,
                "Failed diff against latest revision for shelved file {DepotFile} in CL {ChangeId}",
                depotFile,
                selectedChangeId);
            await _notificationService.NotifyError(ex, "Diff against latest revision failed");
        }
    }

    /// <inheritdoc />
    public async Task ShowDiffAsync(FileDiff diff, bool openInNewWindow = false)
    {
        var diffTool = _diffToolProvider.GetDiffTool();
        await diffTool.Update(diff);
    }

    /// <inheritdoc />
    public async Task ShowExplicitDiffAsync(string leftSpec, string rightSpec, bool openInNewWindow = false)
    {
        if (string.IsNullOrWhiteSpace(leftSpec) || string.IsNullOrWhiteSpace(rightSpec))
        {
            await _notificationService.NotifyWarning("Both file specs are required.", "Diff");
            return;
        }

        try
        {
            if (await TryLaunchExternalDepotDiffAsync(leftSpec, rightSpec))
            {
                return;
            }

            await ShowRequestAsync(DiffRequest.ForExplicitDiff(leftSpec, rightSpec), usePreviewTab: false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed explicit diff for {LeftSpec} vs {RightSpec}", leftSpec, rightSpec);
            await _notificationService.NotifyError(ex, "Diff failed");
        }
    }

    /// <inheritdoc />
    public async Task ShowWorkspaceDiffAgainstSpecAsync(string depotSpec, bool openInNewWindow = false)
    {
        if (string.IsNullOrWhiteSpace(depotSpec))
        {
            await _notificationService.NotifyWarning("No depot spec provided.", "Diff");
            return;
        }

        try
        {
            if (await TryLaunchExternalWorkspaceDiffAsync(depotSpec))
            {
                return;
            }

            await ShowRequestAsync(DiffRequest.ForWorkspaceSpec(depotSpec), usePreviewTab: false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed workspace diff for {DepotSpec}", depotSpec);
            await _notificationService.NotifyError(ex, "Diff failed");
        }
    }

    /// <inheritdoc />
    public async Task DiffAgainstLatestRevisionAsync(string depotFile, bool openInNewWindow = false)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            await _notificationService.NotifyWarning("No file specified", "Diff against latest revision");
            return;
        }

        try
        {
            string headSpec = BuildLatestRevisionSpec(depotFile);
            if (await TryLaunchExternalWorkspaceDiffAsync(headSpec))
            {
                return;
            }

            string description = $"{FormatSpecForHeader(headSpec)} vs workspace";
            await ShowRequestAsync(DiffRequest.ForWorkspaceSpec(headSpec, description), usePreviewTab: false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed diff against latest revision for {DepotFile}", depotFile);
            await _notificationService.NotifyError(ex, "Diff against latest revision failed");
        }
    }

    /// <inheritdoc />
    public void InvalidateDiffsForFiles(IReadOnlyList<string> depotFiles)
    {
        // Currently a no-op as diffs are fetched on-demand.
        // This method exists for future caching implementations where
        // we might need to clear cached diff results after sync operations.
        _logger.Debug("Invalidating diffs for {Count} files (no-op in current implementation)", depotFiles.Count);
    }

    internal static string BuildLatestRevisionSpec(string depotFile) => $"{depotFile}#head";

    internal static string ExtractDepotPath(string fileSpec)
    {
        if (string.IsNullOrWhiteSpace(fileSpec))
        {
            return fileSpec;
        }

        int hashIndex = fileSpec.IndexOf('#', StringComparison.Ordinal);
        int atIndex = fileSpec.IndexOf('@', StringComparison.Ordinal);
        int cutoff = -1;

        if (hashIndex >= 0 && atIndex >= 0)
        {
            cutoff = Math.Min(hashIndex, atIndex);
        }
        else if (hashIndex >= 0)
        {
            cutoff = hashIndex;
        }
        else if (atIndex >= 0)
        {
            cutoff = atIndex;
        }

        return cutoff > 0 ? fileSpec[..cutoff] : fileSpec;
    }

    private Task ShowRequestAsync(DiffRequest request, bool usePreviewTab)
    {
        DiffToolViewModel diffTool = _diffToolProvider.GetDiffTool();
        if (usePreviewTab)
        {
            diffTool.QueueDiffRequest(request);
            return Task.CompletedTask;
        }

        return diffTool.OpenRequestAsSnapshotAsync(request);
    }

    private async Task<bool> TryLaunchExternalDepotDiffAsync(string leftSpec, string rightSpec)
    {
        if (!_externalDiffService.IsConfigured)
        {
            return false;
        }

        if (!IsDepotSpec(leftSpec) || !IsDepotSpec(rightSpec))
        {
            return false;
        }

        return await _externalDiffService.LaunchDepotDiffAsync(leftSpec, rightSpec);
    }

    private async Task<bool> TryLaunchExternalWorkspaceDiffAsync(string depotSpec)
    {
        if (!_externalDiffService.IsConfigured)
        {
            return false;
        }

        if (!IsDepotSpec(depotSpec))
        {
            return false;
        }

        string? localPath = await ResolveWorkspaceLocalPathAsync(depotSpec);
        if (string.IsNullOrWhiteSpace(localPath))
        {
            _logger.Debug("External diff skipped for {DepotSpec} because no workspace path could be resolved.", depotSpec);
            return false;
        }

        return await _externalDiffService.LaunchWorkspaceDiffAsync(depotSpec, localPath);
    }

    private async Task<bool> TryLaunchExternalDiffRequestAsync(DiffRequest request)
    {
        if (!_externalDiffService.IsConfigured)
        {
            return false;
        }

        return request.Type switch
        {
            DiffRequestType.SubmittedChange => await TryLaunchExternalSubmittedChangeDiffAsync(request),
            DiffRequestType.PendingFile when request.IsShelved => await TryLaunchExternalShelvedPendingDiffAsync(request),
            DiffRequestType.PendingFile => await TryLaunchExternalPendingDiffAsync(request),
            DiffRequestType.Explicit => await TryLaunchExternalExplicitDiffAsync(request),
            DiffRequestType.WorkspaceAgainstSpec => await TryLaunchExternalWorkspaceRequestAsync(request),
            _ => false
        };
    }

    private async Task<bool> TryLaunchExternalSubmittedChangeDiffAsync(DiffRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.DepotFile) || string.IsNullOrWhiteSpace(request.ChangeNumber))
        {
            return false;
        }

        FileLogRecord? fileLog = await _perforceService.FileLogAsync($"{request.DepotFile}@{request.ChangeNumber}", 2);
        if (fileLog == null || fileLog.Changes.Count == 0)
        {
            return false;
        }

        if (fileLog.Changes.Count == 1)
        {
            string currentSpec = $"{fileLog.DepotFile}@{fileLog.Changes[0]}";
            string emptyFile = await CreateEmptyTempFileAsync(fileLog.DepotFile);
            return await _externalDiffService.LaunchWorkspaceDiffAsync(currentSpec, emptyFile);
        }

        long newerChange = fileLog.Changes[0];
        long olderChange = fileLog.Changes[1];
        if (olderChange > newerChange)
        {
            (olderChange, newerChange) = (newerChange, olderChange);
        }

        return await _externalDiffService.LaunchDepotDiffAsync(
            $"{fileLog.DepotFile}@{olderChange}",
            $"{fileLog.DepotFile}@{newerChange}");
    }

    private async Task<bool> TryLaunchExternalPendingDiffAsync(DiffRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.DepotFile))
        {
            return false;
        }

        if (IsAddLikeAction(request.Action))
        {
            string? localPath = await ResolveWorkspaceLocalPathAsync(request.DepotFile);
            if (string.IsNullOrWhiteSpace(localPath) || !File.Exists(localPath))
            {
                return false;
            }

            string emptyFile = await CreateEmptyTempFileAsync(request.DepotFile);
            return await _externalDiffService.LaunchDiffAsync(
                emptyFile,
                localPath,
                "(empty)",
                $"{Path.GetFileName(localPath)} (workspace)");
        }

        IReadOnlyList<FStatRecord> fstats = await _perforceService.FstatAsync(request.DepotFile);
        FStatRecord? record = fstats.FirstOrDefault();
        if (record == null || record.HaveRev <= 0)
        {
            return false;
        }

        return await TryLaunchExternalWorkspaceDiffAsync($"{request.DepotFile}#{record.HaveRev}");
    }

    private async Task<bool> TryLaunchExternalShelvedPendingDiffAsync(DiffRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.DepotFile) || string.IsNullOrWhiteSpace(request.ChangeNumber))
        {
            return false;
        }

        string shelvedSpec = $"{request.DepotFile}@={request.ChangeNumber}";
        if (IsAddLikeAction(request.Action))
        {
            string emptyFile = await CreateEmptyTempFileAsync(request.DepotFile);
            return await _externalDiffService.LaunchWorkspaceDiffAsync(shelvedSpec, emptyFile);
        }

        IReadOnlyList<FStatRecord> fstats = await _perforceService.FstatShelvedAsync(request.DepotFile, request.ChangeNumber);
        FStatRecord? record = fstats.FirstOrDefault();
        if (record == null)
        {
            return false;
        }

        int baseRevNum = record.Rev > 0
            ? record.Rev
            : record.HaveRev > 0
                ? record.HaveRev
                : record.HeadRev > 0
                    ? record.HeadRev
                    : 0;

        if (baseRevNum <= 0)
        {
            string emptyFile = await CreateEmptyTempFileAsync(request.DepotFile);
            return await _externalDiffService.LaunchWorkspaceDiffAsync(shelvedSpec, emptyFile);
        }

        return await _externalDiffService.LaunchDepotDiffAsync($"{request.DepotFile}#{baseRevNum}", shelvedSpec);
    }

    private async Task<bool> TryLaunchExternalExplicitDiffAsync(DiffRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.LeftSpec) || string.IsNullOrWhiteSpace(request.RightSpec))
        {
            return false;
        }

        if (IsDepotSpec(request.LeftSpec) && IsDepotSpec(request.RightSpec))
        {
            return await _externalDiffService.LaunchDepotDiffAsync(request.LeftSpec, request.RightSpec);
        }

        if (IsDepotSpec(request.LeftSpec) && File.Exists(request.RightSpec))
        {
            return await _externalDiffService.LaunchWorkspaceDiffAsync(request.LeftSpec, request.RightSpec);
        }

        if (File.Exists(request.LeftSpec) && IsDepotSpec(request.RightSpec))
        {
            string depotTemp = await FetchDepotSpecToTempFileAsync(request.RightSpec);
            return await _externalDiffService.LaunchDiffAsync(
                request.LeftSpec,
                depotTemp,
                Path.GetFileName(request.LeftSpec),
                Path.GetFileName(depotTemp));
        }

        return false;
    }

    private async Task<bool> TryLaunchExternalWorkspaceRequestAsync(DiffRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.WorkspaceSpec))
        {
            return false;
        }

        return await TryLaunchExternalWorkspaceDiffAsync(request.WorkspaceSpec);
    }

    private async Task<string?> ResolveWorkspaceLocalPathAsync(string depotSpec)
    {
        string depotPath = ExtractDepotPath(depotSpec);
        if (string.IsNullOrWhiteSpace(depotPath))
        {
            return null;
        }

        WhereRecord? whereRecord = await _perforceService.WhereAsync(depotPath);

        if (whereRecord != null &&
            !whereRecord.Unmap &&
            !string.IsNullOrWhiteSpace(whereRecord.Path))
        {
            return whereRecord.Path;
        }

        IReadOnlyList<FStatRecord> fstats = await _perforceService.FstatAsync(depotPath);
        FStatRecord? fstat = fstats.FirstOrDefault(record => !string.IsNullOrWhiteSpace(record.Path));
        return fstat?.Path;
    }

    private async Task<string> FetchDepotSpecToTempFileAsync(string depotSpec)
    {
        string fileName = Path.GetFileName(ExtractDepotPath(depotSpec));
        string tempDirectory = Path.Combine(Path.GetTempPath(), "B4U_Diff");
        Directory.CreateDirectory(tempDirectory);
        string tempPath = Path.Combine(tempDirectory, $"{Guid.NewGuid():N}-{fileName}");
        await _perforceService.RunRawAsync("print", ["-q", "-o", tempPath, depotSpec]);
        return tempPath;
    }

    private static async Task<string> CreateEmptyTempFileAsync(string sourceSpec)
    {
        string tempDirectory = Path.Combine(Path.GetTempPath(), "B4U_Diff");
        Directory.CreateDirectory(tempDirectory);
        string fileName = Path.GetFileName(ExtractDepotPath(sourceSpec));
        string tempPath = Path.Combine(tempDirectory, $"{Guid.NewGuid():N}-empty-{fileName}");
        await File.WriteAllTextAsync(tempPath, string.Empty);
        return tempPath;
    }

    private static bool IsDepotSpec(string spec)
    {
        return !string.IsNullOrWhiteSpace(spec) &&
               spec.StartsWith("//", StringComparison.Ordinal);
    }

    private static bool IsAddLikeAction(string? action)
    {
        return string.Equals(action, "add", StringComparison.OrdinalIgnoreCase)
            || string.Equals(action, "branch", StringComparison.OrdinalIgnoreCase)
            || string.Equals(action, "move/add", StringComparison.OrdinalIgnoreCase);
    }

    private static string FormatSpecForHeader(string spec)
    {
        string normalized = spec.Replace('\\', '/');
        int specifierIndex = normalized.IndexOfAny(['#', '@']);
        string path = specifierIndex > 0 ? normalized[..specifierIndex] : normalized;
        int lastSlash = path.LastIndexOf('/');
        string fileName = lastSlash >= 0 && lastSlash < path.Length - 1
            ? path[(lastSlash + 1)..]
            : path;

        if (specifierIndex < 0 || specifierIndex >= normalized.Length - 1)
        {
            return fileName;
        }

        string suffix = normalized[specifierIndex..];
        return suffix.StartsWith("@=", StringComparison.Ordinal)
            ? $"{fileName} shelf {suffix}"
            : $"{fileName}{suffix}";
    }

    private async Task<(string? HaveSpec, string? HeadSpec, string? ShelvedSpec)> GetShelvedComparisonSpecsAsync(
        string depotFile,
        string changeId)
    {
        IReadOnlyList<FStatRecord> fstats = await _perforceService.FstatShelvedAsync(depotFile, changeId);
        FStatRecord? record = fstats.FirstOrDefault();
        if (record == null)
        {
            return (null, null, null);
        }

        string? haveSpec = null;
        if (record.HaveRev > 0)
        {
            haveSpec = $"{depotFile}#{record.HaveRev}";
        }

        string? headSpec = null;
        if (record.HeadRev > 0)
        {
            headSpec = $"{depotFile}#{record.HeadRev}";
        }

        string shelvedSpec = $"{depotFile}@={changeId}";
        return (haveSpec, headSpec, shelvedSpec);
    }
}
