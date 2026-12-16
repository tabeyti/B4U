using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using B4U.Perforce;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services.Tools;

/// <summary>
/// Provides branch spec management and integration query operations.
/// </summary>
public sealed class BranchService : IBranchService
{
    private readonly PerforceService _p4;
    private readonly ILogger _logger;

    public BranchService(PerforceService p4, ILogger logger)
    {
        _p4 = p4;
        _logger = logger;
    }

    public async Task<IReadOnlyList<BranchRecord>> ListBranchesAsync(
        string? nameFilter = null,
        string? ownerFilter = null,
        int maxResults = 500,
        CancellationToken ct = default)
    {
        try
        {
            return await _p4.BranchesAsync(nameFilter, ownerFilter, maxResults, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to list branches (filter={Filter}, owner={Owner})", nameFilter, ownerFilter);
            return [];
        }
    }

    public async Task<BranchSpecRecord?> GetBranchSpecAsync(string name, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        try
        {
            return await _p4.GetBranchSpecAsync(name, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to get branch spec '{BranchName}'", name);
            return null;
        }
    }

    public async Task<SpecSaveResult> SaveBranchSpecAsync(BranchSpecRecord spec, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(spec.Branch))
        {
            return new SpecSaveResult { Message = "Branch name is required." };
        }

        try
        {
            return await _p4.SaveBranchSpecAsync(spec, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to save branch spec '{BranchName}'", spec.Branch);
            return new SpecSaveResult { Message = ex.Message };
        }
    }

    public async Task<bool> DeleteBranchSpecAsync(string name, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        try
        {
            return await _p4.DeleteBranchSpecAsync(name, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to delete branch spec '{BranchName}'", name);
            return false;
        }
    }

    public async Task<IReadOnlyList<InterchangeRecord>> GetInterchangesAsync(
        string branchSpec,
        bool reverse = false,
        int maxResults = 200,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(branchSpec))
        {
            return [];
        }

        try
        {
            return await _p4.InterchangesAsync(branchSpec, reverse, maxResults, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to get interchanges for branch '{BranchSpec}' (reverse={Reverse})", branchSpec, reverse);
            return [];
        }
    }

    public async Task<IReadOnlyList<InterchangeRecord>> GetInterchangesByPathAsync(
        string fromPath,
        string toPath,
        int maxResults = 200,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(fromPath) || string.IsNullOrWhiteSpace(toPath))
        {
            return [];
        }

        try
        {
            return await _p4.InterchangesByPathAsync(fromPath, toPath, maxResults, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to get interchanges from '{From}' to '{To}'", fromPath, toPath);
            return [];
        }
    }

    public async Task<IReadOnlyList<IntegratedRecord>> GetIntegrationHistoryAsync(
        string depotPath,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(depotPath))
        {
            return [];
        }

        try
        {
            return await _p4.IntegratedAsync(depotPath, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to get integration history for '{Path}'", depotPath);
            return [];
        }
    }

    public async Task<IReadOnlyList<IntegratePreviewRecord>> PreviewIntegrateAsync(
        string branchSpec,
        bool reverse = false,
        string? targetChangelist = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(branchSpec))
        {
            return [];
        }

        try
        {
            return await _p4.IntegratePreviewAsync(branchSpec, reverse, targetChangelist, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to preview integrate for branch '{BranchSpec}' (reverse={Reverse})", branchSpec, reverse);
            return [];
        }
    }

    public async Task<IstatRecord?> GetStreamIntegrationStatusAsync(
        string stream,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(stream))
        {
            return null;
        }

        try
        {
            return await _p4.IstatAsync(stream, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to get istat for stream '{Stream}'", stream);
            return null;
        }
    }

    public async Task<IReadOnlyList<BranchDiffEntry>> GetBranchDiffSummaryAsync(
        string branchSpec,
        bool reverse = false,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(branchSpec))
        {
            return [];
        }

        try
        {
            string? output = await _p4.Diff2BranchSummaryAsync(branchSpec, reverse, ct).ConfigureAwait(false);
            return BranchDiffSummaryParser.Parse(output);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to get branch diff summary for '{BranchSpec}' (reverse={Reverse})", branchSpec, reverse);
            return [];
        }
    }
}
