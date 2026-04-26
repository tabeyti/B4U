using System;
using System.Collections.Generic;

namespace B4U.Models.Swarm;

/// <summary>
/// Represents a Helix Swarm review
/// </summary>
public class SwarmReview
{
    public int Id { get; set; }
    public string Author { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public SwarmReviewState State { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime UpdatedDate { get; set; }
    public List<int> Changes { get; set; } = new();
    public List<SwarmReviewParticipant> Participants { get; set; } = new();
    public int CommentsCount { get; set; }
    public int VotesUp { get; set; }
    public int VotesDown { get; set; }
    public bool TestStatus { get; set; }
    public string TestDetails { get; set; } = string.Empty;
    public string DeployStatus { get; set; } = string.Empty;
    public List<string> Projects { get; set; } = new();
    public List<string> Groups { get; set; } = new();
}

/// <summary>
/// Represents the state of a Swarm review
/// </summary>
public enum SwarmReviewState
{
    None,
    Draft,
    NeedsReview,
    NeedsRevision,
    Approved,
    Rejected,
    Archived,
    Dead
}

/// <summary>
/// Represents a participant in a Swarm review
/// </summary>
public class SwarmReviewParticipant
{
    public string User { get; set; } = string.Empty;
    public SwarmParticipantRole Role { get; set; }
    public SwarmVote? Vote { get; set; }
    public bool Required { get; set; }
}

/// <summary>
/// Represents the role of a participant in a review
/// </summary>
public enum SwarmParticipantRole
{
    Author,
    Reviewer,
    RequiredReviewer,
    Moderator
}

/// <summary>
/// Represents a vote on a review
/// </summary>
public enum SwarmVote
{
    Up,
    Down,
    None
}

/// <summary>
/// Represents a simplified review status for display
/// </summary>
public class SwarmReviewStatus
{
    public int ReviewId { get; set; }
    public SwarmReviewState State { get; set; }
    public int VotesUp { get; set; }
    public int VotesDown { get; set; }
    public int CommentsCount { get; set; }
    public bool TestsPassing { get; set; }
    public DateTime LastUpdated { get; set; }
}
