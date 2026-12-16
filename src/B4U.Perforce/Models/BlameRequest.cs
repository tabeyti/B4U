namespace B4U.Perforce.Models;

/// <summary>
/// Request for loading Perforce annotate output in the Blame tool.
/// </summary>
public sealed class BlameRequest
{
    /// <summary>
    /// Depot file path or revision spec passed to p4 annotate.
    /// </summary>
    public required string FileSpec { get; init; }

    /// <summary>
    /// Branch or integration tracing mode.
    /// </summary>
    public BlameTraceMode TraceMode { get; init; } = BlameTraceMode.Direct;

    /// <summary>
    /// Include deleted lines via p4 annotate -a.
    /// </summary>
    public bool ShowDeletedLines { get; init; }

    /// <summary>
    /// Whitespace comparison mode.
    /// </summary>
    public BlameWhitespaceMode WhitespaceMode { get; init; } = BlameWhitespaceMode.None;

    /// <summary>
    /// Creates a blame request for a depot file or revision spec.
    /// </summary>
    public static BlameRequest ForFileSpec(string fileSpec) => new() { FileSpec = fileSpec };

    /// <summary>
    /// Creates a copy with updated annotate options.
    /// </summary>
    public BlameRequest WithOptions(BlameTraceMode traceMode, bool showDeletedLines, BlameWhitespaceMode whitespaceMode) =>
        new()
        {
            FileSpec = FileSpec,
            TraceMode = traceMode,
            ShowDeletedLines = showDeletedLines,
            WhitespaceMode = whitespaceMode
        };
}

/// <summary>
/// Controls whether p4 annotate follows file history through integrations.
/// </summary>
public enum BlameTraceMode
{
    Direct,
    Branches,
    Integrations
}

/// <summary>
/// Controls p4 annotate whitespace handling.
/// </summary>
public enum BlameWhitespaceMode
{
    None,
    IgnoreLineEndings,
    IgnoreWhitespaceChanges,
    IgnoreAllWhitespace
}
