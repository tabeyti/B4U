using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace B4U.Models.CodeReview;

/// <summary>
/// A single reaction type on a comment (e.g. 1f44d -> ["alice", "bob"]).
/// </summary>
public sealed class CommentReaction
{
    /// <summary>
    /// The reaction emoji key returned by Swarm (emoji hexcode, e.g. "1f44d", "1fae1").
    /// </summary>
    public string Emoji { get; init; } = string.Empty;

    /// <summary>
    /// Users who added this reaction.
    /// </summary>
    public IReadOnlyList<string> Users { get; init; } = [];

    /// <summary>
    /// Whether the current user has added this reaction.
    /// </summary>
    public bool HasCurrentUser { get; init; }

    /// <summary>
    /// Emoji-datasource image key for rendering this reaction.
    /// </summary>
    public string ImageCode => ReactionEmojis.ToImageCode(Emoji);
}

/// <summary>
/// Reaction emoji helpers aligned with Swarm's modern emoji-datasource usage.
/// </summary>
public static class ReactionEmojis
{
    private const string EmojiCdnBase = "https://cdn.jsdelivr.net/npm/emoji-datasource-apple/img/apple/64";

    /// <summary>
    /// Picker reactions represented as Swarm-compatible emoji hex keys.
    /// </summary>
    public static readonly IReadOnlyList<ReactionPickerEmoji> FallbackPickerEmojis =
    [
        new("1f44d", "Thumbs Up"),
        new("1f44e", "Thumbs Down"),
        new("2764-fe0f", "Heart"),
        new("1f389", "Celebration"),
        new("1f602", "Laugh"),
        new("1fae1", "Salute"),
        new("1f680", "Rocket"),
        new("1f440", "Eyes"),
    ];

    /// <summary>
    /// Builds a jsDelivr emoji-datasource icon URL for a Swarm reaction key.
    /// </summary>
    public static string ToImageUrl(string emoji)
    {
        string imageCode = ToImageCode(emoji);
        return string.IsNullOrWhiteSpace(imageCode)
            ? string.Empty
            : $"{EmojiCdnBase}/{imageCode}.png";
    }

    /// <summary>
    /// Converts Swarm reaction keys and legacy gemoji aliases to emoji-datasource image keys.
    /// </summary>
    public static string ToImageCode(string emoji)
    {
        if (string.IsNullOrWhiteSpace(emoji))
        {
            return string.Empty;
        }

        string normalized = emoji.Trim().ToLowerInvariant();
        return normalized switch
        {
            "+1" or "thumbsup" => "1f44d",
            "-1" or "thumbsdown" => "1f44e",
            "heart" or "2764" => "2764-fe0f",
            "tada" => "1f389",
            "laugh" or "laughing" => "1f606",
            "joy" => "1f602",
            "confused" => "1f615",
            "rocket" => "1f680",
            "eyes" => "1f440",
            _ => normalized
        };
    }
}

/// <summary>
/// One emoji item in the reaction picker.
/// </summary>
public sealed class ReactionPickerEmoji
{
    public ReactionPickerEmoji(
        string emoji,
        string label,
        string? imageCode = null,
        string? category = null,
        int sortOrder = int.MaxValue)
    {
        Emoji = emoji;
        Label = label;
        ImageCode = string.IsNullOrWhiteSpace(imageCode)
            ? ReactionEmojis.ToImageCode(emoji)
            : imageCode;
        Category = category ?? string.Empty;
        SortOrder = sortOrder;
    }

    public string Emoji { get; }
    public string Label { get; }
    public string ImageCode { get; }
    public string Category { get; }
    public int SortOrder { get; }
}

/// <summary>
/// Loads the emoji picker registry from the same emoji-datasource-apple package Swarm uses for images.
/// </summary>
public static class ReactionEmojiRegistry
{
    private const string EmojiDataUrl = "https://cdn.jsdelivr.net/npm/emoji-datasource-apple/emoji.json";
    private static readonly HttpClient HttpClient = new();
    private static readonly Lazy<Task<IReadOnlyList<ReactionPickerEmoji>>> PickerEmojis = new(LoadPickerEmojisAsync);

    public static Task<IReadOnlyList<ReactionPickerEmoji>> GetPickerEmojisAsync()
    {
        return PickerEmojis.Value;
    }

    private static async Task<IReadOnlyList<ReactionPickerEmoji>> LoadPickerEmojisAsync()
    {
        try
        {
            using Stream stream = await HttpClient.GetStreamAsync(EmojiDataUrl).ConfigureAwait(false);
            using JsonDocument document = await JsonDocument.ParseAsync(stream).ConfigureAwait(false);

            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return ReactionEmojis.FallbackPickerEmojis;
            }

            List<ReactionPickerEmoji> emojis = [];
            foreach (JsonElement element in document.RootElement.EnumerateArray())
            {
                if (!HasAppleImage(element))
                {
                    continue;
                }

                string emoji = ReadString(element, "unified").ToLowerInvariant();
                string image = Path.GetFileNameWithoutExtension(ReadString(element, "image")).ToLowerInvariant();
                string label = ReadString(element, "name");
                string shortName = ReadString(element, "short_name");
                string category = ReadString(element, "category");
                int sortOrder = ReadInt(element, "sort_order");

                if (string.IsNullOrWhiteSpace(emoji) || string.IsNullOrWhiteSpace(image))
                {
                    continue;
                }

                emojis.Add(new ReactionPickerEmoji(
                    emoji,
                    string.IsNullOrWhiteSpace(label) ? shortName : label,
                    image,
                    category,
                    sortOrder));
            }

            return emojis
                .OrderBy(e => e.SortOrder)
                .ThenBy(e => e.Label, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return ReactionEmojis.FallbackPickerEmojis;
        }
    }

    private static bool HasAppleImage(JsonElement element)
    {
        if (!element.TryGetProperty("has_img_apple", out JsonElement hasImage))
        {
            return true;
        }

        return hasImage.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number => hasImage.TryGetInt32(out int numeric) && numeric != 0,
            _ => true
        };
    }

    private static string ReadString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out JsonElement property) && property.ValueKind == JsonValueKind.String
            ? property.GetString() ?? string.Empty
            : string.Empty;
    }

    private static int ReadInt(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out JsonElement property) && property.TryGetInt32(out int value)
            ? value
            : int.MaxValue;
    }
}
