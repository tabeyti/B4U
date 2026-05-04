using System.Collections.Generic;

namespace B4U.Models.Search;

/// <summary>
/// Represents a Perforce command planned by the Search tool.
/// </summary>
/// <param name="Verb">The Perforce command verb.</param>
/// <param name="Arguments">The argument list passed to the command.</param>
public sealed record PlannedPerforceCommand(string Verb, IReadOnlyList<string> Arguments)
{
    /// <summary>
    /// Returns a display-only command string for the UI.
    /// </summary>
    public string DisplayText => $"p4 {Verb} {string.Join(" ", Arguments)}".TrimEnd();
}
