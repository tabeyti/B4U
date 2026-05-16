using System.Collections.Generic;
using System.Text.Json;
using B4U.Models.Swarm;
using B4U.Services.Tools;
using Xunit;

namespace B4U.Tests;

public class SwarmReviewMapperTests
{
    [Fact]
    public void ParseReviewState_MapsKnownAndUnknownValues()
    {
        Assert.Equal(SwarmReviewState.Draft, SwarmReviewMapper.ParseReviewState("draft"));
        Assert.Equal(SwarmReviewState.NeedsRevision, SwarmReviewMapper.ParseReviewState("needsrevision"));
        Assert.Equal(SwarmReviewState.NeedsReview, SwarmReviewMapper.ParseReviewState("something-else"));
        Assert.Equal(SwarmReviewState.NeedsReview, SwarmReviewMapper.ParseReviewState(null));
    }

    [Fact]
    public void ToReviewStatus_MapsCoreFields()
    {
        var api = new SwarmService.SwarmApiReview
        {
            Id = 55,
            State = "approved",
            Created = 100,
            Updated = 200,
            TestStatus = "pass",
            Comments = new SwarmService.SwarmApiComments { Count = 7 },
            Votes = new SwarmService.SwarmApiVotes { Up = 3, Down = 1 }
        };

        SwarmReviewStatus result = SwarmReviewMapper.ToReviewStatus(api);

        Assert.Equal(55, result.ReviewId);
        Assert.Equal(SwarmReviewState.Approved, result.State);
        Assert.Equal(3, result.VotesUp);
        Assert.Equal(1, result.VotesDown);
        Assert.Equal(7, result.CommentsCount);
        Assert.True(result.TestsPassing);
    }

    [Fact]
    public void ToReview_MapsParticipantsAndDetails()
    {
        JsonElement details = JsonSerializer.Deserialize<JsonElement>("[\"line1\",\"line2\"]");
        JsonElement participantData = JsonSerializer.Deserialize<JsonElement>("{\"required\":true,\"vote\":{\"value\":-1}}");

        var api = new SwarmService.SwarmApiReview
        {
            Id = 11,
            Author = "alice",
            Description = "desc",
            State = "needsreview",
            Created = 100,
            Updated = 101,
            Changes = new List<int> { 1234 },
            Comments = new SwarmService.SwarmApiComments { Count = 2 },
            Votes = new SwarmService.SwarmApiVotes { Up = 1, Down = 0 },
            TestStatus = "fail",
            TestDetails = details,
            DeployStatus = "queued",
            Participants = new List<string> { "alice", "bob" },
            ParticipantsData = new Dictionary<string, JsonElement> { ["bob"] = participantData }
        };

        SwarmReview result = SwarmReviewMapper.ToReview(api);

        Assert.Equal("line1" + System.Environment.NewLine + "line2", result.TestDetails);
        Assert.Equal(2, result.Participants.Count);
        Assert.Contains(result.Participants, p => p.User == "alice" && p.Role == SwarmParticipantRole.Author);
        Assert.Contains(result.Participants, p => p.User == "bob" && p.Role == SwarmParticipantRole.RequiredReviewer && p.Vote == SwarmVote.Down);
    }
}
