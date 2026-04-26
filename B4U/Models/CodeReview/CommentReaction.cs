using System.Collections.Generic;

namespace B4U.Models.CodeReview;

/// <summary>
/// A single reaction type on a comment (e.g. thumbsup → ["alice", "bob"]).
/// </summary>
public sealed class CommentReaction
{
    /// <summary>
    /// The gemoji key for this reaction (e.g. "thumbsup", "heart", "tada").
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
    /// Display-friendly icon key for rendering (maps gemoji → icon library key).
    /// </summary>
    public string IconKey { get; init; } = string.Empty;
}

/// <summary>
/// Well-known gemoji keys supported by the Swarm reaction API.
/// The API currently only documents "thumbsup" but the reaction dict structure
/// is generic so we model common emojis for the picker UI.
/// </summary>
public static class ReactionEmojis
{
    public const string ThumbsUp = "thumbsup";
    public const string ThumbsDown = "thumbsdown";
    public const string Heart = "heart";
    public const string Tada = "tada";
    public const string Laugh = "laugh";
    public const string Confused = "confused";
    public const string Rocket = "rocket";
    public const string Eyes = "eyes";

    /// <summary>
    /// All emojis available in the reaction picker, in display order.
    /// </summary>
    public static readonly (string Emoji, string IconKey, string Label)[] PickerEmojis =
    [
        (ThumbsUp, "fa-thumbs-up", "Thumbs Up"),
        (ThumbsDown, "fa-thumbs-down", "Thumbs Down"),
        (Heart, "fa-heart", "Heart"),
        (Tada, "fa-gift", "Celebration"),
        (Laugh, "fa-face-laugh-squint", "Laugh"),
        (Confused, "fa-face-meh", "Confused"),
        (Rocket, "fa-rocket", "Rocket"),
        (Eyes, "fa-eye", "Eyes"),
    ];

    /// <summary>
    /// Maps a gemoji key to the best available icon library key.
    /// Falls back to a generic star icon for unknown emojis.
    /// </summary>
    public static string ToIconKey(string emoji) => emoji switch
    {
        ThumbsUp => "fa-thumbs-up",
        ThumbsDown => "fa-thumbs-down",
        Heart => "fa-heart",
        Tada => "fa-gift",
        Laugh => "fa-face-laugh-squint",
        Confused => "fa-face-meh",
        Rocket => "fa-rocket",
        Eyes => "fa-eye",
        _ => "fa-face-smile"
    };
}
