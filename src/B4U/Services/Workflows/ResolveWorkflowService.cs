using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Tools;
using Serilog;

namespace B4U.Services.Workflows;

/// <summary>
/// Coordinates resolve tool launch flows.
/// </summary>
public class ResolveWorkflowService : IResolveWorkflowService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly ResolveToolViewModel _resolveToolViewModel;
    private readonly DockFactory _dockFactory;
    private readonly INotificationService _notificationService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ResolveWorkflowService"/> class.
    /// </summary>
    public ResolveWorkflowService(
        ILogger logger,
        PerforceService perforceService,
        ResolveToolViewModel resolveToolViewModel,
        DockFactory dockFactory,
        INotificationService notificationService)
    {
        _logger = logger;
        _perforceService = perforceService;
        _resolveToolViewModel = resolveToolViewModel;
        _dockFactory = dockFactory;
        _notificationService = notificationService;
    }

    /// <inheritdoc />
    public async Task ShowResolveToolForFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null)
    {
        List<string> files = depotFiles
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (files.Count == 0)
        {
            await _notificationService.NotifyWarning("No unresolved files were provided.", "Resolve");
            return;
        }

        await _resolveToolViewModel.LoadSessionAsync(new ResolveLaunchRequest
        {
            DepotFiles = files,
            ChangeId = changeId,
            SourceLabel = string.IsNullOrWhiteSpace(changeId)
                ? "Resolve Selected Files"
                : $"Resolve CL {changeId}"
        });
        _dockFactory.ShowTool(_resolveToolViewModel);
    }

    /// <inheritdoc />
    public async Task ShowResolveToolForChangesAsync(IReadOnlyList<string> changeIds)
    {
        List<string> normalized = changeIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (normalized.Count == 0)
        {
            await _notificationService.NotifyWarning("No changelists were provided.", "Resolve");
            return;
        }

        var depotFiles = new List<string>();
        foreach (string changeId in normalized)
        {
            IReadOnlyList<FStatRecord> unresolved = await _perforceService.GetUnresolvedFilesInChangeAsync(changeId);
            depotFiles.AddRange(unresolved
                .Select(record => record.DepotFile)
                .Where(path => !string.IsNullOrWhiteSpace(path)));
        }

        depotFiles = depotFiles
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (depotFiles.Count == 0)
        {
            await _notificationService.NotifyWarning("The selected changelists do not have unresolved files.", "Resolve");
            return;
        }

        await _resolveToolViewModel.LoadSessionAsync(new ResolveLaunchRequest
        {
            DepotFiles = depotFiles,
            SourceLabel = normalized.Count == 1
                ? $"Resolve CL {normalized[0]}"
                : $"Resolve {normalized.Count} changelists"
        });
        _dockFactory.ShowTool(_resolveToolViewModel);
    }
}
