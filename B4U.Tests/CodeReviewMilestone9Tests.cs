using Avalonia.Headless.XUnit;
using B4U.Controls;
using B4U.Models.CodeReview;
using B4U.Models.Swarm;
using B4U.Services;
using B4U.Services.Base;
using B4U.Tests.Stubs;

namespace B4U.Tests;

/// <summary>
/// Tests for Milestone 9 features: participant vote display, line comment metadata,
/// UserLinkControl properties, and vote API wiring.
/// </summary>
public sealed class CodeReviewMilestone9Tests
{
    [AvaloniaFact]
    public void UserLinkControl_DefaultFontSize_UsesSafeEffectiveFontSize()
    {
        var control = new UserLinkControl();

        Assert.True(control.EffectiveFontSize > 0);
    }

    [AvaloniaFact]
    public void UserLinkControl_PositiveFontSize_UsesRequestedFontSize()
    {
        var control = new UserLinkControl
        {
            FontSize = 14
        };

        Assert.Equal(14d, control.EffectiveFontSize);
    }

    // ──────────────────────────────────────────────────────────────
    // CodeReviewParticipant vote display properties
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void Participant_VoteNone_HasVotedIsFalse()
    {
        var p = new CodeReviewParticipant { User = "alice", Vote = SwarmVote.None };

        Assert.False(p.HasVoted);
        Assert.False(p.HasVotedUp);
        Assert.False(p.HasVotedDown);
    }

    [Fact]
    public void Participant_VoteUp_HasVotedUpIsTrue()
    {
        var p = new CodeReviewParticipant { User = "bob", Vote = SwarmVote.Up };

        Assert.True(p.HasVoted);
        Assert.True(p.HasVotedUp);
        Assert.False(p.HasVotedDown);
    }

    [Fact]
    public void Participant_VoteDown_HasVotedDownIsTrue()
    {
        var p = new CodeReviewParticipant { User = "carol", Vote = SwarmVote.Down };

        Assert.True(p.HasVoted);
        Assert.False(p.HasVotedUp);
        Assert.True(p.HasVotedDown);
    }

    [Fact]
    public void Participant_DefaultVote_IsNone()
    {
        var p = new CodeReviewParticipant { User = "dave" };

        Assert.Equal(SwarmVote.None, p.Vote);
        Assert.False(p.HasVoted);
    }

    // ──────────────────────────────────────────────────────────────
    // Line comment metadata (PostFileCommentAsync populates LeftLine/StartLine/EndLine)
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task PostFileCommentAsync_WithRightLine_SetsLineMetadata()
    {
        var capturingSwarm = new CapturingSwarmService();
        var service = new CodeReviewService(
            Serilog.Log.Logger,
            capturingSwarm,
            new StubPerforceService());

        await service.PostFileCommentAsync(42, "fix this", "//depot/main/foo.cs", rightLine: 10, version: 2);

        Assert.NotNull(capturingSwarm.LastCommentRequest);
        Assert.Equal("//depot/main/foo.cs", capturingSwarm.LastCommentRequest!.File);
        Assert.Equal(10, capturingSwarm.LastCommentRequest.LeftLine);
        Assert.Null(capturingSwarm.LastCommentRequest.RightLine);
        Assert.Equal(10, capturingSwarm.LastCommentRequest.StartLine);
        Assert.Equal(10, capturingSwarm.LastCommentRequest.EndLine);
        Assert.Equal(2, capturingSwarm.LastCommentRequest.Version);
    }

    [Fact]
    public async Task PostFileCommentAsync_WithoutRightLine_LeavesLineMetadataNull()
    {
        var capturingSwarm = new CapturingSwarmService();
        var service = new CodeReviewService(
            Serilog.Log.Logger,
            capturingSwarm,
            new StubPerforceService());

        await service.PostFileCommentAsync(42, "general file comment", "//depot/main/bar.cs");

        Assert.NotNull(capturingSwarm.LastCommentRequest);
        Assert.Equal("//depot/main/bar.cs", capturingSwarm.LastCommentRequest!.File);
        Assert.Null(capturingSwarm.LastCommentRequest.LeftLine);
        Assert.Null(capturingSwarm.LastCommentRequest.RightLine);
        Assert.Null(capturingSwarm.LastCommentRequest.StartLine);
        Assert.Null(capturingSwarm.LastCommentRequest.EndLine);
    }

    // ──────────────────────────────────────────────────────────────
    // SwarmPostCommentRequest model validation
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void SwarmPostCommentRequest_AllFieldsPopulated()
    {
        var req = new SwarmPostCommentRequest
        {
            Body = "Hello",
            File = "//depot/main/test.cs",
            LeftLine = 5,
            RightLine = null,
            Version = 3,
            StartLine = 5,
            EndLine = 5,
            Content = "base64content",
            TaskState = "open"
        };

        Assert.Equal("Hello", req.Body);
        Assert.Equal("//depot/main/test.cs", req.File);
        Assert.Equal(5, req.LeftLine);
        Assert.Null(req.RightLine);
        Assert.Equal(3, req.Version);
        Assert.Equal(5, req.StartLine);
        Assert.Equal(5, req.EndLine);
        Assert.Equal("base64content", req.Content);
        Assert.Equal("open", req.TaskState);
    }

    // ──────────────────────────────────────────────────────────────
    // VoteOnReviewAsync service wiring
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task VoteOnReviewAsync_DelegatesToSwarmService()
    {
        var capturingSwarm = new VoteCapturingSwarmService();
        var service = new CodeReviewService(
            Serilog.Log.Logger,
            capturingSwarm,
            new StubPerforceService());

        await service.VoteOnReviewAsync(123, "up");

        Assert.Equal(123, capturingSwarm.LastVoteReviewId);
        Assert.Equal("up", capturingSwarm.LastVoteValue);
    }

    [Fact]
    public async Task VoteOnReviewAsync_Down_DelegatesToSwarmService()
    {
        var capturingSwarm = new VoteCapturingSwarmService();
        var service = new CodeReviewService(
            Serilog.Log.Logger,
            capturingSwarm,
            new StubPerforceService());

        await service.VoteOnReviewAsync(456, "down");

        Assert.Equal(456, capturingSwarm.LastVoteReviewId);
        Assert.Equal("down", capturingSwarm.LastVoteValue);
    }

    // ──────────────────────────────────────────────────────────────
    // Participant role mapping preserves vote state
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void ParticipantRole_AuthorHasVoteNone()
    {
        var p = new CodeReviewParticipant
        {
            User = "author",
            Role = CodeReviewParticipantRole.Author,
            Vote = SwarmVote.None
        };

        Assert.Equal(CodeReviewParticipantRole.Author, p.Role);
        Assert.False(p.HasVoted);
    }

    [Fact]
    public void ParticipantRole_RequiredReviewerWithUpVote()
    {
        var p = new CodeReviewParticipant
        {
            User = "reviewer",
            Role = CodeReviewParticipantRole.RequiredReviewer,
            Vote = SwarmVote.Up,
            Required = true
        };

        Assert.Equal(CodeReviewParticipantRole.RequiredReviewer, p.Role);
        Assert.True(p.Required);
        Assert.True(p.HasVotedUp);
        Assert.True(p.HasVoted);
    }
}

/// <summary>
/// Capturing stub that records vote calls for assertion.
/// </summary>
internal sealed class VoteCapturingSwarmService : CodeReviewStubSwarmService
{
    public int? LastVoteReviewId { get; private set; }
    public string? LastVoteValue { get; private set; }

    public override Task<bool> VoteOnReviewAsync(int reviewId, string vote, int? version = null)
    {
        LastVoteReviewId = reviewId;
        LastVoteValue = vote;
        return Task.FromResult(true);
    }
}
