using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using B4U.Models.Search;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;

namespace B4U.Services.Tools;

/// <summary>
/// Default Search tool service.
/// </summary>
public sealed class SearchService : ISearchService
{
    private readonly PerforceService _perforceService;

    /// <summary>
    /// Initializes a new instance of the <see cref="SearchService"/> class.
    /// </summary>
    /// <param name="perforceService">The Perforce service.</param>
    public SearchService(PerforceService perforceService)
    {
        _perforceService = perforceService;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<FilesFileRecord>> SearchFilesAsync(
        FileSearchPlan plan,
        CancellationToken cancellationToken = default)
    {
        if (plan.IsBlocked || plan.Command == null)
        {
            throw new InvalidOperationException("Blocked file search plans cannot be executed.");
        }

        cancellationToken.ThrowIfCancellationRequested();
        var request = new FileSearchRequest
        {
            FileSpec = plan.Command.Arguments[^1],
            MaxResults = plan.Query.MaxResults,
            IncludeDeleted = plan.Query.IncludeDeleted,
            IgnoreCase = plan.Query.IgnoreCase
        };
        IReadOnlyList<FilesFileRecord> results = await _perforceService
            .SearchFilesAsync(request, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return results;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ChangeSearchResult>> SearchChangesAsync(
        SearchQueryPlan plan,
        bool allowExpensive,
        CancellationToken cancellationToken = default)
    {
        if (plan.Cost == SearchCost.Blocked)
        {
            throw new InvalidOperationException("Blocked search plans cannot be executed.");
        }

        if (plan.Cost == SearchCost.Expensive && !allowExpensive)
        {
            throw new InvalidOperationException("Expensive search plan requires confirmation.");
        }

        ChangeSearchRequest request = ToRequest(plan.Query);
        IReadOnlyList<ChangeRecord> changes = await _perforceService.SearchChangesAsync(request, cancellationToken).ConfigureAwait(false);
        IEnumerable<ChangeRecord> filtered = ApplyClientFilters(changes, plan.Query);
        return filtered
            .Select(change => new ChangeSearchResult(change, BuildMatchSummary(change, plan.Query)))
            .ToList();
    }

    private static ChangeSearchRequest ToRequest(SearchQuery query)
    {
        string? status = query.Status == ChangeSearchStatus.Any ? null : ToP4Status(query.Status);
        SearchDescriptionMode descriptionMode = string.IsNullOrWhiteSpace(query.DescriptionContains)
            ? query.DescriptionMode
            : SearchDescriptionMode.Full;

        return new ChangeSearchRequest
        {
            FileSpec = SearchQueryPlanner.BuildFilespec(query),
            ExactChangeIds = query.ChangeIds,
            MaxResults = query.MaxResults,
            Status = status,
            User = query.User,
            Client = query.Client,
            IncludeIntegratedChanges = query.IncludeIntegratedChanges,
            FullDescriptions = descriptionMode == SearchDescriptionMode.Full,
            PreviewDescriptions = descriptionMode == SearchDescriptionMode.Preview,
            IncludeTime = true
        };
    }

    private static IEnumerable<ChangeRecord> ApplyClientFilters(IEnumerable<ChangeRecord> changes, SearchQuery query)
    {
        if (string.IsNullOrWhiteSpace(query.DescriptionContains))
        {
            return changes;
        }

        string needle = query.DescriptionContains.Trim();
        return changes.Where(change => change.Desc?.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    private static string BuildMatchSummary(ChangeRecord change, SearchQuery query)
    {
        if (query.ChangeIds.Count > 0)
        {
            return "Exact changelist";
        }

        if (!string.IsNullOrWhiteSpace(query.DescriptionContains)
            && change.Desc?.IndexOf(query.DescriptionContains, StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return "Description match";
        }

        if (!string.IsNullOrWhiteSpace(query.User)
            && string.Equals(change.User, query.User, StringComparison.OrdinalIgnoreCase))
        {
            return "User match";
        }

        if (!string.IsNullOrWhiteSpace(query.Client)
            && string.Equals(change.Client, query.Client, StringComparison.OrdinalIgnoreCase))
        {
            return "Client match";
        }

        return "Server-side match";
    }

    private static string ToP4Status(ChangeSearchStatus status) =>
        status switch
        {
            ChangeSearchStatus.Pending => "pending",
            ChangeSearchStatus.Shelved => "shelved",
            _ => "submitted"
        };
}
