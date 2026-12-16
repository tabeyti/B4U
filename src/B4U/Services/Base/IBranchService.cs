using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;

namespace B4U.Services.Base;

/// <summary>
/// Provides branch spec management and integration query operations.
/// </summary>
public interface IBranchService
{
    /// <summary>
    /// Lists branch specifications on the server.
    /// </summary>
    Task<IReadOnlyList<BranchRecord>> ListBranchesAsync(
        string? nameFilter = null,
        string? ownerFilter = null,
        int maxResults = 500,
        CancellationToken ct = default);

    /// <summary>
    /// Gets a branch spec form by name.
    /// </summary>
    Task<BranchSpecRecord?> GetBranchSpecAsync(string name, CancellationToken ct = default);

    /// <summary>
    /// Creates or updates a branch spec.
    /// </summary>
    Task<SpecSaveResult> SaveBranchSpecAsync(BranchSpecRecord spec, CancellationToken ct = default);

    /// <summary>
    /// Deletes a branch spec by name.
    /// </summary>
    Task<bool> DeleteBranchSpecAsync(string name, CancellationToken ct = default);

    /// <summary>
    /// Lists changelists pending integration using a branch spec.
    /// </summary>
    Task<IReadOnlyList<InterchangeRecord>> GetInterchangesAsync(
        string branchSpec,
        bool reverse = false,
        int maxResults = 200,
        CancellationToken ct = default);

    /// <summary>
    /// Lists changelists pending integration between two depot paths.
    /// </summary>
    Task<IReadOnlyList<InterchangeRecord>> GetInterchangesByPathAsync(
        string fromPath,
        string toPath,
        int maxResults = 200,
        CancellationToken ct = default);

    /// <summary>
    /// Lists integration records for a depot path.
    /// </summary>
    Task<IReadOnlyList<IntegratedRecord>> GetIntegrationHistoryAsync(
        string depotPath,
        CancellationToken ct = default);

    /// <summary>
    /// Previews an integration using a branch spec (dry run).
    /// </summary>
    Task<IReadOnlyList<IntegratePreviewRecord>> PreviewIntegrateAsync(
        string branchSpec,
        bool reverse = false,
        string? targetChangelist = null,
        CancellationToken ct = default);

    /// <summary>
    /// Gets stream integration status.
    /// </summary>
    Task<IstatRecord?> GetStreamIntegrationStatusAsync(
        string stream,
        CancellationToken ct = default);

    /// <summary>
    /// Runs <c>p4 diff2 -q -b branchSpec</c> to get a summary of all file differences
    /// between the two sides of a branch mapping.
    /// </summary>
    Task<IReadOnlyList<BranchDiffEntry>> GetBranchDiffSummaryAsync(
        string branchSpec,
        bool reverse = false,
        CancellationToken ct = default);
}
