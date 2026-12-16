using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace B4U.Models.Swarm;

/// <summary>
/// Extended Swarm API review DTO with full payload (versions, participantsData, transitions).
/// Used for review detail endpoint responses.
/// </summary>
public sealed class SwarmApiReviewDetail
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("author")]
    public string? Author { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("state")]
    public string? State { get; set; }

    [JsonPropertyName("stateLabel")]
    public string? StateLabel { get; set; }

    [JsonPropertyName("created")]
    public long Created { get; set; }

    [JsonPropertyName("updated")]
    public long? Updated { get; set; }

    [JsonPropertyName("changes")]
    public List<int>? Changes { get; set; }

    [JsonPropertyName("commits")]
    public List<int>? Commits { get; set; }

    [JsonPropertyName("commitStatus")]
    public JsonElement? CommitStatus { get; set; }

    [JsonPropertyName("pending")]
    public bool Pending { get; set; }

    [JsonPropertyName("participants")]
    public List<string>? Participants { get; set; }

    /// <summary>
    /// Swarm returns participantsData values as either an empty JSON array ([]) when there
    /// is no data, or a JSON object ({...}) with vote/required/etc. Using JsonElement
    /// accommodates both shapes without a custom converter.
    /// </summary>
    [JsonPropertyName("participantsData")]
    public Dictionary<string, JsonElement>? ParticipantsData { get; set; }

    [JsonPropertyName("approvals")]
    public JsonElement? Approvals { get; set; }

    [JsonPropertyName("hasReviewer")]
    public JsonElement? HasReviewer { get; set; }

    [JsonPropertyName("testStatus")]
    public string? TestStatus { get; set; }

    [JsonPropertyName("testDetails")]
    public JsonElement? TestDetails { get; set; }

    [JsonPropertyName("deployStatus")]
    public string? DeployStatus { get; set; }

    [JsonPropertyName("projects")]
    [JsonConverter(typeof(SwarmProjectsJsonConverter))]
    public Dictionary<string, List<string>>? Projects { get; set; }

    [JsonPropertyName("groups")]
    public List<string>? Groups { get; set; }

    [JsonPropertyName("complexity")]
    public SwarmApiComplexity? Complexity { get; set; }

    [JsonPropertyName("metadata")]
    public SwarmApiReviewMetadata? Metadata { get; set; }

    [JsonPropertyName("versions")]
    public List<SwarmApiVersion>? Versions { get; set; }

    [JsonPropertyName("transitions")]
    public Dictionary<string, string>? Transitions { get; set; }
}

/// <summary>
/// Parsed participant detail extracted from a JsonElement in participantsData.
/// </summary>
public sealed class SwarmApiParticipantDetail
{
    public JsonElement? Vote { get; set; }
    public JsonElement? Required { get; set; }
    public bool NotificationsDisabled { get; set; }

    /// <summary>
    /// Safely parses a participant data JsonElement which may be an empty array ([]) or
    /// an object with vote/required/notificationsDisabled fields.
    /// </summary>
    public static SwarmApiParticipantDetail? FromJsonElement(JsonElement element)
    {
        // Empty array means no data for this participant
        if (element.ValueKind == JsonValueKind.Array)
            return null;

        if (element.ValueKind != JsonValueKind.Object)
            return null;

        var detail = new SwarmApiParticipantDetail();

        if (element.TryGetProperty("vote", out JsonElement voteEl)
            && voteEl.ValueKind == JsonValueKind.Object)
        {
            detail.Vote = voteEl;
        }

        if (element.TryGetProperty("required", out JsonElement reqEl))
        {
            detail.Required = reqEl;
        }

        if (element.TryGetProperty("notificationsDisabled", out JsonElement notifEl)
            && notifEl.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            detail.NotificationsDisabled = notifEl.GetBoolean();
        }

        return detail;
    }
}

/// <summary>
/// Comment count within a review detail response.
/// </summary>
public sealed class SwarmApiCommentCount
{
    [JsonPropertyName("count")]
    public int Count { get; set; }
}

/// <summary>
/// Response envelope for single review detail GET.
/// </summary>
public sealed class SwarmReviewDetailResponse
{
    [JsonPropertyName("error")]
    public string? Error { get; set; }

    [JsonPropertyName("messages")]
    public IReadOnlyList<string>? Messages { get; set; }

    [JsonPropertyName("data")]
    public SwarmReviewDetailDataEnvelope? Data { get; set; }
}

/// <summary>
/// Data envelope within review detail response.
/// </summary>
public sealed class SwarmReviewDetailDataEnvelope
{
    [JsonPropertyName("reviews")]
    public IReadOnlyList<SwarmApiReviewDetail>? Reviews { get; set; }
}

/// <summary>
/// Complexity metrics returned by the Swarm reviews API.
/// </summary>
public sealed class SwarmApiComplexity
{
    [JsonPropertyName("files_modified")]
    public int FilesModified { get; set; }

    [JsonPropertyName("lines_added")]
    public int LinesAdded { get; set; }

    [JsonPropertyName("lines_edited")]
    public int LinesEdited { get; set; }

    [JsonPropertyName("lines_deleted")]
    public int LinesDeleted { get; set; }

    /// <summary>
    /// Total complexity score (sum of all line operations).
    /// </summary>
    public int Total => LinesAdded + LinesEdited + LinesDeleted;
}

/// <summary>
/// Review metadata returned when metadata=true is requested.
/// Contains aggregated comment counts, up-vote users, and down-vote users.
/// </summary>
public sealed class SwarmApiReviewMetadata
{
    /// <summary>
    /// Comment counts as [total, archived] array. First element is total comments.
    /// </summary>
    [JsonPropertyName("comments")]
    public List<int>? Comments { get; set; }

    [JsonPropertyName("upVotes")]
    public List<string>? UpVotes { get; set; }

    [JsonPropertyName("downVotes")]
    public List<string>? DownVotes { get; set; }
}
