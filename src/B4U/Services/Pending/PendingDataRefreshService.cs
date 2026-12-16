using B4U.Extensions;
using B4U.Models.Pending;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ILogger = Serilog.ILogger;

namespace B4U.Services.Pending;

public sealed class PendingDataRefreshService : IPendingDataRefreshService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly ISwarmConnectionState _swarmConnection;
    private readonly ISwarmReviewStatusService _swarmReviewStatuses;

    public PendingDataRefreshService(
        ILogger logger,
        PerforceService perforceService,
        ISwarmConnectionState swarmConnection,
        ISwarmReviewStatusService swarmReviewStatuses)
    {
        _logger = logger;
        _perforceService = perforceService;
        _swarmConnection = swarmConnection;
        _swarmReviewStatuses = swarmReviewStatuses;
    }

    public async Task<PendingRefreshWork> FetchPendingRefreshWorkAsync(string userToLoad, bool isViewingOtherUser, string selectedUser)
    {
        using IDisposable commandGroup = _perforceService.BeginCommandGroup("Refresh Workspace");
        IReadOnlyList<ChangeRecord> changes = await FetchPendingChangesCoreAsync(userToLoad, isViewingOtherUser);

        List<string> changeIds = changes
            .Select(change => change.Change)
            .Where(changeId => !string.IsNullOrWhiteSpace(changeId))
            .ToList();

        Task<IReadOnlyDictionary<string, PendingChangeStatusInfo>> statusInfosTask = FetchPendingStatusInfosCoreAsync(changeIds);
        Task<IReadOnlyDictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>> swarmStatusesTask =
            FetchSwarmStatusesAsync(changeIds, isViewingOtherUser, selectedUser);

        return new PendingRefreshWork
        {
            Snapshot = new PendingRefreshSnapshot
            {
                Changes = changes,
                StatusInfos = await statusInfosTask,
                SwarmStatuses = new Dictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>(StringComparer.OrdinalIgnoreCase)
            },
            SwarmStatusesTask = swarmStatusesTask
        };
    }

    private Task<IReadOnlyList<ChangeRecord>> FetchPendingChangesCoreAsync(string userToLoad, bool isViewingOtherUser)
    {
        return isViewingOtherUser
            ? _perforceService.GetPendingChangesForUserAsync(userToLoad)
            : _perforceService.GetPendingChangesIncludingDefaultAsync();
    }

    private async Task<IReadOnlyDictionary<string, PendingChangeStatusInfo>> FetchPendingStatusInfosCoreAsync(
        IReadOnlyList<string> changeIds)
    {
        return changeIds.Count > 0
            ? await _perforceService.GetPendingChangeStatusBatchAsync(changeIds)
            : new Dictionary<string, PendingChangeStatusInfo>(StringComparer.OrdinalIgnoreCase);
    }

    private async Task<IReadOnlyDictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>> FetchSwarmStatusesAsync(
        IReadOnlyList<string> changeIds,
        bool isViewingOtherUser,
        string selectedUser)
    {
        bool isSwarmConfigured = false;
        try
        {
            await _swarmConnection.RefreshConfigurationAsync();
            isSwarmConfigured = _swarmConnection.IsConfigured;
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to refresh Swarm configuration for pending view");
        }

        if (!isSwarmConfigured || changeIds.Count == 0)
        {
            return new Dictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>(StringComparer.OrdinalIgnoreCase);
        }

        _logger.Information("Fetching Swarm review statuses for user {User}", isViewingOtherUser ? selectedUser : "current");
        try
        {
            return isViewingOtherUser
                ? await _swarmReviewStatuses.GetReviewStatusesForAuthorAsync(changeIds, selectedUser)
                : await _swarmReviewStatuses.GetReviewStatusesAsync(changeIds);
        }
        catch (Exception ex)
        {
            _logger.Warning("Failed to fetch Swarm review statuses: {Message}", ex.Message);
            return new Dictionary<string, B4U.Models.Swarm.SwarmReviewStatus?>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
