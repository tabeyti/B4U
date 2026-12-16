namespace B4U.Models.MergeCopy;

/// <summary>
/// The type of integration operation to perform.
/// </summary>
public enum MergeOperationType
{
    /// <summary>
    /// Classic integration via p4 integrate. Respects branch spec directions.
    /// </summary>
    Integrate,

    /// <summary>
    /// Stream-aware merge via p4 merge.
    /// </summary>
    Merge,

    /// <summary>
    /// Propagate without merge via p4 copy (no resolve needed).
    /// </summary>
    Copy
}
