using System.Collections.Generic;

namespace B4U.Models.Swarm;

/// <summary>
/// Query parameters for listing Swarm reviews.
/// </summary>
public sealed class SwarmReviewListQuery
{
    /// <summary>
    /// Filter by review author username.
    /// </summary>
    public string? Author { get; init; }

    /// <summary>
    /// Filter by participant/reviewer username.
    /// </summary>
    public string? HasReviewer { get; init; }

    /// <summary>
    /// Filter by review state(s).
    /// </summary>
    public IReadOnlyList<string>? States { get; init; }

    /// <summary>
    /// General keyword search.
    /// </summary>
    public string? Keywords { get; init; }

    /// <summary>
    /// Fields to search keywords against.
    /// </summary>
    public IReadOnlyList<string>? KeywordsFields { get; init; }

    /// <summary>
    /// Filter by project(s).
    /// </summary>
    public IReadOnlyList<string>? Projects { get; init; }

    /// <summary>
    /// Filter by participant username (author or reviewer).
    /// Uses keywords + keywordsFields=participants for flexible user search.
    /// </summary>
    public string? Participant { get; init; }

    /// <summary>
    /// Maximum number of results to return.
    /// </summary>
    public int? Max { get; init; }

    /// <summary>
    /// Cursor for pagination (after this review ID).
    /// </summary>
    public int? After { get; init; }

    /// <summary>
    /// When true, request metadata (comments count, upVotes, downVotes) from the API.
    /// </summary>
    public bool Metadata { get; init; }

    /// <summary>
    /// Specific fields to include in the response.
    /// </summary>
    public IReadOnlyList<string>? Fields { get; init; }
}
