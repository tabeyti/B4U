using B4U.Configuration.Base;
using B4U.Models.Search;

namespace B4U.Configuration;

/// <summary>
/// Persisted settings for the Search tool.
/// </summary>
public class SearchToolSettings : IToolSettings
{
    /// <summary>
    /// Default result limit.
    /// </summary>
    public const int DefaultMaxResults = 500;

    /// <summary>
    /// Minimum allowed result limit.
    /// </summary>
    public const int MinMaxResults = 10;

    /// <summary>
    /// Maximum allowed result limit.
    /// </summary>
    public const int MaxMaxResults = 5000;

    /// <summary>
    /// Gets or sets the default result limit.
    /// </summary>
    public int DefaultResultLimit { get; set; } = DefaultMaxResults;

    /// <summary>
    /// Gets or sets the default changelist status.
    /// </summary>
    public ChangeSearchStatus DefaultStatus { get; set; } = ChangeSearchStatus.Submitted;

    /// <summary>
    /// Gets or sets whether expensive searches require confirmation.
    /// </summary>
    public bool RequireConfirmationForExpensiveSearch { get; set; } = true;

    /// <inheritdoc />
    public void ResetToDefaults()
    {
        DefaultResultLimit = DefaultMaxResults;
        DefaultStatus = ChangeSearchStatus.Submitted;
        RequireConfirmationForExpensiveSearch = true;
    }
}
