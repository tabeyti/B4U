using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Xaml.Interactivity;
using B4U.Behaviors;
using B4U.Common;
using B4U.Models;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Routes drag/drop operations to workflow handlers.
/// </summary>
public class DragDropService : IDragDropService
{
    private readonly IFileOperationService _fileOperationService;
    private readonly IChangeGroupService _changeGroupService;
    private readonly IRefreshCoordinator _refreshCoordinator;
    private readonly ILogger _logger;
    private readonly Dictionary<string, DropTargetInfo> _dropTargets = new();

    public event EventHandler<DragStartedEventArgs>? DragStarted;
    public event EventHandler<DragEndedEventArgs>? DragEnded;

    public DragDropService(
        IFileOperationService fileOperationService,
        IChangeGroupService changeGroupService,
        IRefreshCoordinator refreshCoordinator,
        ILogger logger)
    {
        _fileOperationService = fileOperationService;
        _changeGroupService = changeGroupService;
        _refreshCoordinator = refreshCoordinator;
        _logger = logger;
    }

    public async Task<DragDropResult> ExecuteOperationAsync(DragDropOperation operation)
    {
        try
        {
            // Route by source/target view-model types instead of string IDs
            return await ExecuteTypeRoutedOperation(operation);
        }
        catch (Exception ex)
        {
            return DragDropResult.Failed($"Operation failed: {ex.Message}");
        }
    }

    private async Task<DragDropResult> ExecuteTypeRoutedOperation(DragDropOperation operation)
    {
        // Reorder within same control
        if (operation.SourceControl == operation.TargetControl)
            return DragDropResult.Successful("Reorder noop");

        var files = ExtractDepotFiles(operation.DraggedItems);

        var sourceVm = operation.SourceDataContext;
        var targetVm = operation.TargetDataContext;

        // Dragging pending CLs onto a group
        if (targetVm is ChangeGroupItemEntry targetGroup)
        {
            // Prevent groups from being dropped into groups
            if (operation.DraggedItems.OfType<ChangeGroupItemEntry>().Any())
            {
                return DragDropResult.Failed("Cannot drop groups into groups");
            }

            // Extract change IDs from either PendingChangeViewModel or ChangelistBrowserEntry
            var changeIds = new List<string>();
            foreach (var item in operation.DraggedItems)
            {
                string? changeId = item switch
                {
                    PendingChangeViewModel pcvm => pcvm.Change,
                    ChangelistBrowserEntry cbe => cbe.Changelist.Change,
                    _ => null
                };
                if (!string.IsNullOrWhiteSpace(changeId))
                {
                    changeIds.Add(changeId);
                }
            }

            changeIds = changeIds.Distinct().ToList();
            if (changeIds.Count > 0)
            {
                var assignRes = await _changeGroupService.AssignChangesToGroupAsync(targetGroup.ChangeGroupItem.Id, changeIds);
                
                if (assignRes.Success)
                {
                    // Apply refresh plan to update UI after group assignment
                    await _refreshCoordinator.ApplyRefreshPlanAsync(assignRes.Refresh);
                    return DragDropResult.Successful(assignRes.Message);
                }
                else
                {
                    return DragDropResult.Failed(assignRes.Message ?? "Assign to group failed");
                }
            }
        }

        if (files.Count == 0)
            return DragDropResult.Failed("No valid files to operate on");

        // Opened -> Shelved (shelve files in current change)
        if (sourceVm is OpenedFilesGridViewModel && targetVm is ShelvedFilesGridViewModel)
        {
            string? sourceChangeId = ResolveCommonChangeId(operation.DraggedItems);
            var res = await _fileOperationService.ShelveFilesAsync(files, sourceChangeId);
            await _refreshCoordinator.ApplyRefreshPlanAsync(res.Refresh);
            return res.Success ? DragDropResult.Successful(res.Message) : DragDropResult.Failed(res.Message ?? "Shelve failed");
        }

        // Shelved -> Opened (unshelve into current or selected change)
        if (sourceVm is ShelvedFilesGridViewModel && targetVm is OpenedFilesGridViewModel)
        {
            string? sourceChangeId = ResolveCommonChangeId(operation.DraggedItems);
            var res = await _fileOperationService.UnshelveFilesAsync(files, sourceChangeId);
            await _refreshCoordinator.ApplyRefreshPlanAsync(res.Refresh);
            return res.Success ? DragDropResult.Successful(res.Message) : DragDropResult.Failed(res.Message ?? "Unshelve failed");
        }

        // Drop onto a specific changelist row: PendingChangeViewModel
        if (targetVm is ChangelistBrowserEntry targetChange)
        {
            if (sourceVm is OpenedFilesGridViewModel)
            {
                string? sourceChangeId = ResolveCommonChangeId(operation.DraggedItems);
                var res = await _fileOperationService.ReopenFilesToChangeAsync(
                    files,
                    targetChange.Changelist.Change,
                    sourceChangeId);
                await ApplyRefreshPlanTimedAsync(res.Refresh, "reopen-files-to-change");
                return res.Success ? DragDropResult.Successful(res.Message) : DragDropResult.Failed(res.Message ?? "Reopen failed");
            }

            if (sourceVm is ShelvedFilesGridViewModel)
            {
                string? sourceChangeId = ResolveCommonChangeId(operation.DraggedItems);
                var res = await _fileOperationService.UnshelveFilesAsync(files, sourceChangeId, targetChange.Changelist.Change);
                await _refreshCoordinator.ApplyRefreshPlanAsync(res.Refresh);
                return res.Success ? DragDropResult.Successful(res.Message) : DragDropResult.Failed(res.Message ?? "Unshelve failed");
            }
        }

        return DragDropResult.Failed($"No workflow for {sourceVm?.GetType().Name} -> {targetVm?.GetType().Name}");
    }

    private async Task ApplyRefreshPlanTimedAsync(RefreshPlan? plan, string operationName)
    {
        Stopwatch stopwatch = Stopwatch.StartNew();
        await _refreshCoordinator.ApplyRefreshPlanAsync(plan);
        stopwatch.Stop();
        _logger.Information(
            "[Perf] Drag/drop refresh completed in {ElapsedMs}ms for {OperationName}",
            stopwatch.ElapsedMilliseconds,
            operationName);
    }

    private static IReadOnlyList<string> ExtractDepotFiles(object[] dragged)
    {
        return dragged
            .OfType<PendingFileViewModel>()
            .Select(p => p.DepotFile)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct()
            .ToList();
    }

    internal static string? ResolveCommonChangeId(object[] dragged)
    {
        string? changeId = null;
        foreach (PendingFileViewModel item in dragged.OfType<PendingFileViewModel>())
        {
            if (string.IsNullOrWhiteSpace(item.Change))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(changeId))
            {
                changeId = item.Change;
                continue;
            }

            if (!string.Equals(changeId, item.Change, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
        }

        return changeId;
    }

    public void RegisterDropTarget(Control control, string targetId, Type[] acceptedDataTypes)
    {
        var targetInfo = new DropTargetInfo
        {
            Control = control,
            TargetId = targetId,
            AcceptedDataTypes = acceptedDataTypes
        };

        _dropTargets[targetId] = targetInfo;
    }

    public void UnregisterDropTarget(Control control)
    {
        var keysToRemove = new List<string>();

        foreach (var kvp in _dropTargets)
        {
            if (kvp.Value.Control == control)
            {
                keysToRemove.Add(kvp.Key);
            }
        }

        foreach (var key in keysToRemove)
        {
            _dropTargets.Remove(key);
        }
    }

    public bool IsValidDropTarget(string sourceId, string targetId, object[] draggedItems)
    {
        if (sourceId == targetId)
            return false;

        // Check if target is registered and has accepted types
        if (!_dropTargets.TryGetValue(targetId, out var targetInfo) || 
            targetInfo.AcceptedDataTypes.Length == 0)
            return false;

        // Check if any dragged item type is accepted by the target
        foreach (var item in draggedItems)
        {
            var itemType = item.GetType();
            foreach (var acceptedType in targetInfo.AcceptedDataTypes)
            {
                if (acceptedType.IsAssignableFrom(itemType))
                    return true;
            }
        }

        return false;
    }

    public Dictionary<string, Control> GetRegisteredDropTargets()
    {
        var result = new Dictionary<string, Control>();

        foreach (var kvp in _dropTargets)
        {
            result[kvp.Key] = kvp.Value.Control;
        }

        return result;
    }

    public void NotifyDragStarted(Control sourceControl, string sourceId, object[] draggedItems)
    {
        DragStarted?.Invoke(this, new DragStartedEventArgs
        {
            SourceControl = sourceControl,
            SourceId = sourceId,
            DraggedItems = draggedItems
        });
    }

    public void NotifyDragEnded(Control sourceControl, string sourceId, bool success, Control? targetControl = null, string? targetId = null)
    {
        DragEnded?.Invoke(this, new DragEndedEventArgs
        {
            SourceControl = sourceControl,
            SourceId = sourceId,
            Success = success,
            TargetControl = targetControl,
            TargetId = targetId
        });
    }

    public void UpdateDropZoneVisibility(string sourceId, object[] draggedItems, bool showDropZones)
    {
        foreach (var kvp in _dropTargets)
        {
            var targetId = kvp.Key;
            var targetControl = kvp.Value.Control;

            if (targetId == sourceId)
            {
                continue;
            }

            bool shouldUpdate = showDropZones
                ? IsValidDropTarget(sourceId, targetId, draggedItems)
                : true;
            if (!shouldUpdate)
            {
                continue;
            }

            var dropBehavior = GetDropTargetVisualBehavior(targetControl);
            if (dropBehavior is not null)
            {
                if (showDropZones)
                    dropBehavior.ShowDropZone();
                else
                    dropBehavior.HideDropZone();
            }
        }
    }

    public void HighlightDropTarget(string targetId, bool highlight)
    {
        if (_dropTargets.TryGetValue(targetId, out var targetInfo))
        {
            var dropBehavior = GetDropTargetVisualBehavior(targetInfo.Control);
            if (dropBehavior != null)
            {
                if (highlight)
                    dropBehavior.HighlightDropZone();
                else
                    dropBehavior.UnhighlightDropZone();
            }
        }
    }

    private IDropTargetVisualBehavior? GetDropTargetVisualBehavior(Control control)
    {
        // Find the visual drop target behavior attached to this control.
        var behaviors = Interaction.GetBehaviors(control);
        return behaviors?.OfType<IDropTargetVisualBehavior>().FirstOrDefault();
    }
}
