using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using B4U.Models.Swarm;

namespace B4U.Services.Tools;

internal static class SwarmReviewMapper
{
    public static SwarmReviewStatus ToReviewStatus(SwarmService.SwarmApiReview apiReview)
    {
        return new SwarmReviewStatus
        {
            ReviewId = apiReview.Id,
            State = ParseReviewState(apiReview.State),
            VotesUp = apiReview.Votes?.Up ?? 0,
            VotesDown = apiReview.Votes?.Down ?? 0,
            CommentsCount = apiReview.Comments?.Count ?? 0,
            TestsPassing = apiReview.TestStatus == "pass",
            LastUpdated = DateTimeOffset.FromUnixTimeSeconds(apiReview.Updated ?? apiReview.Created).DateTime
        };
    }

    public static SwarmReview ToReview(SwarmService.SwarmApiReview apiReview)
    {
        return new SwarmReview
        {
            Id = apiReview.Id,
            Author = apiReview.Author ?? string.Empty,
            Description = apiReview.Description ?? string.Empty,
            State = ParseReviewState(apiReview.State),
            CreatedDate = DateTimeOffset.FromUnixTimeSeconds(apiReview.Created).DateTime,
            UpdatedDate = DateTimeOffset.FromUnixTimeSeconds(apiReview.Updated ?? apiReview.Created).DateTime,
            Changes = apiReview.Changes ?? new List<int>(),
            CommentsCount = apiReview.Comments?.Count ?? 0,
            VotesUp = apiReview.Votes?.Up ?? 0,
            VotesDown = apiReview.Votes?.Down ?? 0,
            TestStatus = apiReview.TestStatus == "pass",
            TestDetails = ConvertDetailValue(apiReview.TestDetails),
            DeployStatus = apiReview.DeployStatus ?? string.Empty,
            Projects = apiReview.Projects?.Keys.ToList() ?? new List<string>(),
            Groups = apiReview.Groups ?? new List<string>(),
            Participants = ConvertParticipants(apiReview.Participants, apiReview.ParticipantsData, apiReview.Author)
        };
    }

    public static SwarmReviewState ParseReviewState(string? state)
    {
        return state?.ToLower() switch
        {
            "draft" => SwarmReviewState.Draft,
            "needsreview" => SwarmReviewState.NeedsReview,
            "needsrevision" => SwarmReviewState.NeedsRevision,
            "approved" => SwarmReviewState.Approved,
            "rejected" => SwarmReviewState.Rejected,
            "archived" => SwarmReviewState.Archived,
            "dead" => SwarmReviewState.Dead,
            _ => SwarmReviewState.NeedsReview
        };
    }

    private static string ConvertDetailValue(JsonElement? detail)
    {
        if (detail == null)
        {
            return string.Empty;
        }

        JsonElement element = detail.Value;
        return element.ValueKind switch
        {
            JsonValueKind.String => element.GetString() ?? string.Empty,
            JsonValueKind.Array => string.Join(
                Environment.NewLine,
                element.EnumerateArray().Select(item => item.ValueKind == JsonValueKind.String ? item.GetString() : item.ToString())),
            JsonValueKind.Null => string.Empty,
            JsonValueKind.Undefined => string.Empty,
            _ => element.ToString()
        };
    }

    private static List<SwarmReviewParticipant> ConvertParticipants(
        List<string>? participants,
        Dictionary<string, JsonElement>? participantsData,
        string? author)
    {
        var userNames = new HashSet<string>(StringComparer.Ordinal);
        if (participants != null)
        {
            foreach (string participant in participants)
            {
                if (!string.IsNullOrWhiteSpace(participant))
                {
                    userNames.Add(participant);
                }
            }
        }

        if (participantsData != null)
        {
            foreach (string participant in participantsData.Keys)
            {
                if (!string.IsNullOrWhiteSpace(participant))
                {
                    userNames.Add(participant);
                }
            }
        }

        return userNames.Select(userName =>
        {
            SwarmApiParticipantDetail? participantData = null;
            if (participantsData != null && participantsData.TryGetValue(userName, out JsonElement rawElement))
            {
                participantData = SwarmApiParticipantDetail.FromJsonElement(rawElement);
            }

            bool isRequired = IsRequiredParticipant(participantData?.Required);
            SwarmVote vote = ParseParticipantVote(participantData?.Vote);

            return new SwarmReviewParticipant
            {
                User = userName,
                Role = string.Equals(userName, author, StringComparison.Ordinal)
                    ? SwarmParticipantRole.Author
                    : isRequired
                        ? SwarmParticipantRole.RequiredReviewer
                        : SwarmParticipantRole.Reviewer,
                Vote = vote,
                Required = isRequired
            };
        }).ToList();
    }

    private static bool IsRequiredParticipant(JsonElement? requiredElement)
    {
        if (requiredElement == null)
        {
            return false;
        }

        JsonElement value = requiredElement.Value;
        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String => value.GetString() switch
            {
                "1" => true,
                string s when bool.TryParse(s, out bool parsed) => parsed,
                _ => false
            },
            JsonValueKind.Number => value.TryGetInt32(out int numberValue) && numberValue != 0,
            _ => false
        };
    }

    private static SwarmVote ParseParticipantVote(JsonElement? voteElement)
    {
        if (voteElement == null || voteElement.Value.ValueKind != JsonValueKind.Object)
        {
            return SwarmVote.None;
        }

        JsonElement voteObject = voteElement.Value;
        if (!voteObject.TryGetProperty("value", out JsonElement valueElement))
        {
            return SwarmVote.None;
        }

        if (!valueElement.TryGetInt32(out int numericVote))
        {
            return SwarmVote.None;
        }

        if (numericVote > 0)
        {
            return SwarmVote.Up;
        }

        if (numericVote < 0)
        {
            return SwarmVote.Down;
        }

        return SwarmVote.None;
    }
}
