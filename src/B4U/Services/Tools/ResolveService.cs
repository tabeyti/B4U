using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using B4U.Core.Models;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services.Tools;

/// <summary>
/// Service that loads unresolved files into a session and applies resolve actions.
/// </summary>
public sealed class ResolveService : IResolveService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;

    public ResolveService(ILogger logger, PerforceService perforceService)
    {
        _logger = logger;
        _perforceService = perforceService;
    }

    public async Task<ResolveSession> LoadSessionAsync(ResolveLaunchRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        List<string> depotFiles = request.DepotFiles
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (depotFiles.Count == 0)
        {
            return new ResolveSession
            {
                SourceLabel = request.SourceLabel ?? "Resolve"
            };
        }

        IReadOnlyList<FStatRecord> unresolvedRecords = !string.IsNullOrWhiteSpace(request.ChangeId)
            ? await _perforceService.GetUnresolvedFilesInChangeAsync(request.ChangeId, cancellationToken).ConfigureAwait(false)
            : await _perforceService.GetUnresolvedFilesAsync(depotFiles, cancellationToken).ConfigureAwait(false);

        Dictionary<string, FStatRecord> unresolvedByDepot = unresolvedRecords
            .Where(record => !string.IsNullOrWhiteSpace(record.DepotFile))
            .GroupBy(record => record.DepotFile, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToDictionary(record => record.DepotFile, StringComparer.OrdinalIgnoreCase);

        List<string> unresolvedDepotFiles = depotFiles
            .Where(unresolvedByDepot.ContainsKey)
            .ToList();

        // Get detailed resolve records including diff chunk counts
        IReadOnlyList<ResolveRecord> resolveRecords = unresolvedDepotFiles.Count == 0
            ? []
            : await _perforceService.GetDetailedResolveRecordsAsync(
                unresolvedDepotFiles,
                request.ChangeId,
                cancellationToken).ConfigureAwait(false);

        // Index resolve records by fromFile (depot path)
        Dictionary<string, ResolveRecord> resolveByDepot = resolveRecords
            .Where(record => !string.IsNullOrWhiteSpace(record.FromFile))
            .GroupBy(record => record.FromFile, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToDictionary(record => record.FromFile, StringComparer.OrdinalIgnoreCase);

        IReadOnlyList<WhereRecord> whereRecords = unresolvedDepotFiles.Count == 0
            ? []
            : await _perforceService.WhereAsync(unresolvedDepotFiles, cancellationToken).ConfigureAwait(false);

        Dictionary<string, WhereRecord> whereByDepot = whereRecords
            .Where(record => !string.IsNullOrWhiteSpace(record.DepotFile))
            .GroupBy(record => record.DepotFile, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToDictionary(record => record.DepotFile, StringComparer.OrdinalIgnoreCase);

        var items = new List<ResolveItem>(unresolvedDepotFiles.Count);
        foreach (string depotFile in unresolvedDepotFiles.OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            FStatRecord unresolvedRecord = unresolvedByDepot[depotFile];
            whereByDepot.TryGetValue(depotFile, out WhereRecord? whereRecord);
            resolveByDepot.TryGetValue(depotFile, out ResolveRecord? resolveRecord);

            // Use base revision from resolve record (startFromRev) - this is the common ancestor
            int baseRevision = resolveRecord?.BaseRevision > 0 
                ? resolveRecord.BaseRevision 
                : (unresolvedRecord.HaveRev > 0 ? unresolvedRecord.HaveRev : 0);
            
            // Use theirs revision from resolve record (endFromRev) - this is what they submitted
            int headRevision = resolveRecord?.TheirsRevision > 0
                ? resolveRecord.TheirsRevision
                : (unresolvedRecord.HeadRev > 0 ? unresolvedRecord.HeadRev : baseRevision);
            
            string fileType = !string.IsNullOrWhiteSpace(unresolvedRecord.HeadType)
                ? unresolvedRecord.HeadType
                : unresolvedRecord.PathType;

            // Use BaseSpec from resolve record (fromFile#startFromRev)
            string baseSpec = !string.IsNullOrWhiteSpace(resolveRecord?.BaseSpec)
                ? resolveRecord.BaseSpec
                : (baseRevision > 0 ? $"{depotFile}#{baseRevision}" : string.Empty);

            // Use TheirsSpec from resolve record (fromFile#endFromRev)
            string theirsSpec = !string.IsNullOrWhiteSpace(resolveRecord?.TheirsSpec)
                ? resolveRecord.TheirsSpec
                : (headRevision > 0 ? $"{depotFile}#{headRevision}" : depotFile);

            items.Add(new ResolveItem
            {
                DepotFile = depotFile,
                ClientFile = whereRecord?.ClientFile ?? unresolvedRecord.ClientFile,
                LocalPath = whereRecord?.Path ?? unresolvedRecord.Path,
                ChangeId = unresolvedRecord.Change,
                Action = unresolvedRecord.Action,
                FileType = fileType,
                BaseRevision = baseRevision,
                HeadRevision = headRevision,
                BaseSpec = baseSpec,
                TheirsSpec = theirsSpec,
                IsContentResolve = resolveRecord?.ResolveType == "content",
                RawPreviewText = resolveRecord?.ContentResolveType ?? string.Empty,
                RawBaseText = string.Empty,
                DiffChunksYours = resolveRecord?.DiffChunksYours ?? 0,
                DiffChunksTheirs = resolveRecord?.DiffChunksTheirs ?? 0,
                DiffChunksBoth = resolveRecord?.DiffChunksBoth ?? 0,
                DiffChunksConflicting = resolveRecord?.DiffChunksConflicting ?? 0
            });
        }

        var skipped = depotFiles
            .Where(path => !unresolvedByDepot.ContainsKey(path))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new ResolveSession
        {
            Items = items,
            RequestedDepotFiles = depotFiles,
            SkippedDepotFiles = skipped,
            SummaryPreviewText = string.Empty,
            PreviewText = string.Empty,
            SourceLabel = request.SourceLabel ?? "Resolve"
        };
    }

    public async Task<ResolveSession> LoadAllUnresolvedAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<FStatRecord> unresolvedRecords = await _perforceService.GetAllUnresolvedFilesAsync(cancellationToken).ConfigureAwait(false);

        if (unresolvedRecords.Count == 0)
        {
            return new ResolveSession
            {
                SourceLabel = "All Unresolved Files"
            };
        }

        List<string> depotFiles = unresolvedRecords
            .Select(r => r.DepotFile)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        Dictionary<string, FStatRecord> unresolvedByDepot = unresolvedRecords
            .Where(record => !string.IsNullOrWhiteSpace(record.DepotFile))
            .GroupBy(record => record.DepotFile, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToDictionary(record => record.DepotFile, StringComparer.OrdinalIgnoreCase);

        // Get detailed resolve records including diff chunk counts
        IReadOnlyList<ResolveRecord> resolveRecords = await _perforceService.GetDetailedResolveRecordsAsync(
            depotFiles,
            changeId: null,
            cancellationToken).ConfigureAwait(false);

        Dictionary<string, ResolveRecord> resolveByDepot = resolveRecords
            .Where(record => !string.IsNullOrWhiteSpace(record.FromFile))
            .GroupBy(record => record.FromFile, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToDictionary(record => record.FromFile, StringComparer.OrdinalIgnoreCase);

        IReadOnlyList<WhereRecord> whereRecords = await _perforceService.WhereAsync(depotFiles, cancellationToken).ConfigureAwait(false);

        Dictionary<string, WhereRecord> whereByDepot = whereRecords
            .Where(record => !string.IsNullOrWhiteSpace(record.DepotFile))
            .GroupBy(record => record.DepotFile, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .ToDictionary(record => record.DepotFile, StringComparer.OrdinalIgnoreCase);

        var items = new List<ResolveItem>(depotFiles.Count);
        foreach (string depotFile in depotFiles.OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            FStatRecord unresolvedRecord = unresolvedByDepot[depotFile];
            whereByDepot.TryGetValue(depotFile, out WhereRecord? whereRecord);
            resolveByDepot.TryGetValue(depotFile, out ResolveRecord? resolveRecord);

            int baseRevision = resolveRecord?.BaseRevision > 0
                ? resolveRecord.BaseRevision
                : (unresolvedRecord.HaveRev > 0 ? unresolvedRecord.HaveRev : 0);

            int headRevision = resolveRecord?.TheirsRevision > 0
                ? resolveRecord.TheirsRevision
                : (unresolvedRecord.HeadRev > 0 ? unresolvedRecord.HeadRev : baseRevision);

            string fileType = !string.IsNullOrWhiteSpace(unresolvedRecord.HeadType)
                ? unresolvedRecord.HeadType
                : unresolvedRecord.PathType;

            string baseSpec = !string.IsNullOrWhiteSpace(resolveRecord?.BaseSpec)
                ? resolveRecord.BaseSpec
                : (baseRevision > 0 ? $"{depotFile}#{baseRevision}" : string.Empty);

            string theirsSpec = !string.IsNullOrWhiteSpace(resolveRecord?.TheirsSpec)
                ? resolveRecord.TheirsSpec
                : (headRevision > 0 ? $"{depotFile}#{headRevision}" : depotFile);

            items.Add(new ResolveItem
            {
                DepotFile = depotFile,
                ClientFile = whereRecord?.ClientFile ?? unresolvedRecord.ClientFile,
                LocalPath = whereRecord?.Path ?? unresolvedRecord.Path,
                ChangeId = unresolvedRecord.Change,
                Action = unresolvedRecord.Action,
                FileType = fileType,
                BaseRevision = baseRevision,
                HeadRevision = headRevision,
                BaseSpec = baseSpec,
                TheirsSpec = theirsSpec,
                IsContentResolve = resolveRecord?.ResolveType == "content",
                RawPreviewText = resolveRecord?.ContentResolveType ?? string.Empty,
                RawBaseText = string.Empty,
                DiffChunksYours = resolveRecord?.DiffChunksYours ?? 0,
                DiffChunksTheirs = resolveRecord?.DiffChunksTheirs ?? 0,
                DiffChunksBoth = resolveRecord?.DiffChunksBoth ?? 0,
                DiffChunksConflicting = resolveRecord?.DiffChunksConflicting ?? 0
            });
        }

        return new ResolveSession
        {
            Items = items,
            RequestedDepotFiles = depotFiles,
            SkippedDepotFiles = [],
            SummaryPreviewText = string.Empty,
            PreviewText = string.Empty,
            SourceLabel = "All Unresolved Files"
        };
    }

    public async Task<ResolveApplyResult> ApplyAsync(
        IReadOnlyList<ResolveItem> items,
        ResolveAction action,
        string? changeId = null,
        CancellationToken cancellationToken = default)
    {
        if (items == null || items.Count == 0)
        {
            return new ResolveApplyResult
            {
                CommandResult = new CommandResult
                {
                    Success = false,
                    Message = "No files provided for resolve."
                }
            };
        }

        List<string> depotFiles = items
            .Select(item => item.DepotFile)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (depotFiles.Count == 0)
        {
            return new ResolveApplyResult
            {
                CommandResult = new CommandResult
                {
                    Success = false,
                    Message = "No files provided for resolve."
                }
            };
        }

        string effectiveChangeId = changeId
            ?? items.Select(item => item.ChangeId).FirstOrDefault(id => !string.IsNullOrWhiteSpace(id))
            ?? string.Empty;

        string rawOutput = await _perforceService.ResolveAsync(action, depotFiles, string.IsNullOrWhiteSpace(effectiveChangeId) ? null : effectiveChangeId, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<FStatRecord> remainingRecords = !string.IsNullOrWhiteSpace(effectiveChangeId)
            ? await _perforceService.GetUnresolvedFilesInChangeAsync(effectiveChangeId, cancellationToken).ConfigureAwait(false)
            : await _perforceService.GetUnresolvedFilesAsync(depotFiles, cancellationToken).ConfigureAwait(false);

        HashSet<string> remainingDepotFiles = remainingRecords
            .Select(record => record.DepotFile)
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        List<string> resolvedDepotFiles = depotFiles
            .Where(path => !remainingDepotFiles.Contains(path))
            .ToList();

        var refreshPlan = new RefreshPlan();
        foreach (string change in items.Select(item => item.ChangeId).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            refreshPlan.AddOpened(change);
            refreshPlan.AddPendingStatus(change);
            refreshPlan.AddPendingList(change);
        }

        var commandResult = new CommandResult
        {
            Success = resolvedDepotFiles.Count > 0,
            Message = resolvedDepotFiles.Count == depotFiles.Count
                ? $"Resolved {resolvedDepotFiles.Count} file(s)."
                : resolvedDepotFiles.Count > 0
                    ? $"Resolved {resolvedDepotFiles.Count} of {depotFiles.Count} file(s)."
                    : "No files were resolved.",
            AffectedCount = resolvedDepotFiles.Count,
            TargetChangeId = string.IsNullOrWhiteSpace(effectiveChangeId) ? null : effectiveChangeId,
            Refresh = refreshPlan,
            RawOutput = rawOutput
        };

        return new ResolveApplyResult
        {
            CommandResult = commandResult,
            ResolvedDepotFiles = resolvedDepotFiles,
            RemainingDepotFiles = remainingDepotFiles.ToList(),
            RawOutput = rawOutput
        };
    }
}
