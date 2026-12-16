using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using B4U.Models.Swarm;

namespace B4U.Services.Tools;

internal sealed class SwarmReviewDetailListResponse
{
    public List<SwarmApiReviewDetail>? Reviews { get; set; }
    public SwarmReviewDetailListDataEnvelope? Data { get; set; }
    public int? LastSeen { get; set; }
}

internal sealed class SwarmReviewDetailListDataEnvelope
{
    public List<SwarmApiReviewDetail>? Reviews { get; set; }
}

internal sealed class SwarmSingleCommentResponse
{
    public SwarmSingleCommentDataEnvelope? Data { get; set; }
}

internal sealed class SwarmSingleCommentDataEnvelope
{
    public IReadOnlyList<SwarmApiComment>? Comments { get; set; }
}

internal sealed class SwarmFileReadByResponse
{
    public string[]? ReadBy { get; set; }
    public SwarmFileReadByDataEnvelope? Data { get; set; }
    public IReadOnlyList<SwarmFileReadState>? FilesInfo { get; set; }
}

internal sealed class SwarmFileReadByDataEnvelope
{
    public IReadOnlyList<SwarmFileReadState>? FilesInfo { get; set; }
}

internal sealed class SwarmReviewsResponse
{
    public List<SwarmApiReview>? Reviews { get; set; }
    public SwarmReviewsDataEnvelope? Data { get; set; }
}

internal sealed class SwarmReviewResponse
{
    public string? Error { get; set; }
    public List<string>? Messages { get; set; }
    public SwarmReviewDataEnvelope? Data { get; set; }
}

internal sealed class SwarmReviewsDataEnvelope
{
    public List<SwarmApiReview>? Reviews { get; set; }
}

internal sealed class SwarmReviewDataEnvelope
{
    public List<SwarmApiReview>? Review { get; set; }
}

internal sealed class SwarmApiReview
{
    public int Id { get; set; }
    public string? Author { get; set; }
    public string? Description { get; set; }
    public string? State { get; set; }
    public long Created { get; set; }
    public long? Updated { get; set; }
    public List<int>? Changes { get; set; }
    public SwarmApiComments? Comments { get; set; }
    public SwarmApiVotes? Votes { get; set; }
    public List<string>? Participants { get; set; }
    public Dictionary<string, JsonElement>? ParticipantsData { get; set; }
    public string? TestStatus { get; set; }
    public JsonElement? TestDetails { get; set; }
    public string? DeployStatus { get; set; }
    [JsonConverter(typeof(SwarmProjectsJsonConverter))]
    public Dictionary<string, List<string>>? Projects { get; set; }
    public List<string>? Groups { get; set; }
}

internal sealed class SwarmApiComments
{
    public int Count { get; set; }
}

internal sealed class SwarmApiVotes
{
    public int Up { get; set; }
    public int Down { get; set; }
}

internal sealed class SwarmProjectsResponse
{
    public List<SwarmApiProject>? Projects { get; set; }
}

internal sealed class SwarmApiProject
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

internal sealed class SwarmGroupsResponse
{
    public List<SwarmApiGroup>? Groups { get; set; }
}

internal sealed class SwarmApiGroup
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

internal sealed class SwarmUserInfoResponse
{
    public SwarmUserInfoDataEnvelope? Data { get; set; }
    public List<SwarmUserInfo>? Users { get; set; }
}

internal sealed class SwarmUserInfoDataEnvelope
{
    public List<SwarmUserInfo>? Users { get; set; }
}
