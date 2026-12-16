using B4U.Models.Swarm;

namespace B4U.Models.CodeReview;

/// <summary>
/// User with role, vote state, required flag.
/// </summary>
public sealed class CodeReviewParticipant
{
    public string User { get; init; } = string.Empty;
    public CodeReviewParticipantRole Role { get; init; }
    public SwarmVote Vote { get; init; } = SwarmVote.None;
    public bool Required { get; init; }

    public bool HasVotedUp => Vote == SwarmVote.Up;
    public bool HasVotedDown => Vote == SwarmVote.Down;
    public bool HasVoted => Vote != SwarmVote.None;
}

/// <summary>
/// Participant role in a code review.
/// </summary>
public enum CodeReviewParticipantRole
{
    Author,
    Reviewer,
    RequiredReviewer,
    Moderator
}
