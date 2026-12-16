using System.Text.Json.Serialization;

namespace B4U.Models.Swarm;

/// <summary>
/// Represents user information returned by the Swarm users API (v11).
/// Endpoint: api/v11/users/{username}?fields[]=avatar&amp;fields[]=User&amp;fields[]=FullName&amp;fields[]=Email
/// </summary>
public class SwarmUserInfo
{
    /// <summary>
    /// The Perforce username.
    /// </summary>
    public string User { get; set; } = string.Empty;

    /// <summary>
    /// The user's full name.
    /// </summary>
    public string? FullName { get; set; }

    /// <summary>
    /// The user's email address.
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    /// The avatar URL configured for this user in Swarm.
    /// May be a Gravatar URL or a custom avatar provider URL depending on Swarm configuration.
    /// </summary>
    [JsonConverter(typeof(SwarmStringOrObjectJsonConverter))]
    public string? Avatar { get; set; }
}
