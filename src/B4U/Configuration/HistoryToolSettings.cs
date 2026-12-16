using B4U.Configuration.Base;

namespace B4U.Configuration;

/// <summary>
/// Persisted settings for the History tool.
/// </summary>
public class HistoryToolSettings : IToolSettings
{
    public const int DefaultMaxResults = 1000;
    public const int MinMaxResults = 10;
    public const int MaxMaxResults = 5000;

    /// <summary>
    /// When true, submitted changes open into a single reused Submitted Change tool instance.
    /// </summary>
    public bool BindToSubmittedInstance { get; set; }

    /// <summary>
    /// Maximum number of submitted changes to load per refresh.
    /// </summary>
    public int MaxResults { get; set; } = DefaultMaxResults;

    /// <inheritdoc />
    public void ResetToDefaults()
    {
        BindToSubmittedInstance = false;
        MaxResults = DefaultMaxResults;
    }
}
