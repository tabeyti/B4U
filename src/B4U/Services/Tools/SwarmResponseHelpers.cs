using System;
using System.Collections.Generic;
using System.Text;
using B4U.Models.Swarm;

namespace B4U.Services.Tools;

internal static class SwarmResponseHelpers
{
    public static string BuildListReviewsQuery(SwarmReviewListQuery query)
    {
        var sb = new StringBuilder("reviews?");
        bool first = true;

        void Append(string key, string value)
        {
            if (!first) sb.Append('&');
            sb.Append(key).Append('=').Append(Uri.EscapeDataString(value));
            first = false;
        }

        if (!string.IsNullOrWhiteSpace(query.Author))
        {
            Append("keywords", query.Author);
            Append("keywordsFields[]", "author");
        }

        if (!string.IsNullOrWhiteSpace(query.HasReviewer))
        {
            Append("hasReviewer", query.HasReviewer);
        }

        if (query.States is { Count: > 0 })
        {
            foreach (string state in query.States)
            {
                Append("state[]", state);
            }
        }

        if (!string.IsNullOrWhiteSpace(query.Keywords) && string.IsNullOrWhiteSpace(query.Author))
        {
            Append("keywords", query.Keywords);
            if (query.KeywordsFields is { Count: > 0 })
            {
                foreach (string field in query.KeywordsFields)
                {
                    Append("keywordsFields[]", field);
                }
            }
        }

        if (query.Projects is { Count: > 0 })
        {
            foreach (string project in query.Projects)
            {
                Append("project[]", project);
            }
        }

        if (query.Max.HasValue)
        {
            Append("max", query.Max.Value.ToString());
        }

        if (query.After.HasValue)
        {
            Append("after", query.After.Value.ToString());
        }

        if (query.Metadata)
        {
            Append("metadata", "true");
            Append("fields[]", "metadata");
        }

        if (!string.IsNullOrWhiteSpace(query.Participant) && string.IsNullOrWhiteSpace(query.Author))
        {
            Append("keywords", query.Participant);
            Append("keywordsFields[]", "participants");
        }

        if (query.Fields is { Count: > 0 })
        {
            foreach (string field in query.Fields)
            {
                Append("fields[]", field);
            }
        }

        return sb.ToString();
    }

    public static List<SwarmApiReviewDetail> GetReviewDetailsFromListResponse(SwarmReviewDetailListResponse? response)
    {
        if (response?.Data?.Reviews != null)
        {
            return response.Data.Reviews;
        }

        if (response?.Reviews != null)
        {
            return response.Reviews;
        }

        return new List<SwarmApiReviewDetail>();
    }

    public static string BuildReviewsForChangeQuery(string changeId, bool statusOnly)
    {
        string encodedChangeId = Uri.EscapeDataString(changeId);
        var queryBuilder = new StringBuilder($"reviews?keywordsFields[]=changes&keywords={encodedChangeId}");
        if (!statusOnly)
        {
            return queryBuilder.ToString();
        }

        queryBuilder.Append("&fields[]=id");
        queryBuilder.Append("&fields[]=state");
        queryBuilder.Append("&fields[]=votes");
        queryBuilder.Append("&fields[]=comments");
        queryBuilder.Append("&fields[]=testStatus");
        queryBuilder.Append("&fields[]=updated");
        queryBuilder.Append("&fields[]=created");
        queryBuilder.Append("&fields[]=changes");

        return queryBuilder.ToString();
    }

    public static List<SwarmApiReview> GetReviewsFromResponse(SwarmReviewsResponse? response)
    {
        if (response?.Data?.Reviews != null)
        {
            return response.Data.Reviews;
        }

        if (response?.Reviews != null)
        {
            return response.Reviews;
        }

        return new List<SwarmApiReview>();
    }

    public static SwarmApiReview? GetReviewFromResponse(SwarmReviewResponse? response)
    {
        if (response?.Data?.Review != null && response.Data.Review.Count > 0)
        {
            return response.Data.Review[0];
        }

        return null;
    }
}
