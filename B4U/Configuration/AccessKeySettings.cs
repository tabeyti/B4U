using System;

namespace B4U.Configuration;

/// <summary>
/// Stores accepted access-key metadata for lightweight offline app gating.
/// </summary>
public sealed class AccessKeySettings
{
    /// <summary>
    /// Signed access key token last accepted by the application.
    /// </summary>
    public string? Token { get; set; }

    /// <summary>
    /// Subject or recipient embedded in the accepted key.
    /// </summary>
    public string? Subject { get; set; }

    /// <summary>
    /// Expiration timestamp embedded in the accepted key, if any.
    /// </summary>
    public DateTimeOffset? ExpiresUtc { get; set; }

    /// <summary>
    /// Timestamp when this installation accepted the key.
    /// </summary>
    public DateTimeOffset? AcceptedUtc { get; set; }

    /// <summary>
    /// Creates a copy of these settings.
    /// </summary>
    public AccessKeySettings Clone()
    {
        return new AccessKeySettings
        {
            Token = Token,
            Subject = Subject,
            ExpiresUtc = ExpiresUtc,
            AcceptedUtc = AcceptedUtc
        };
    }
}
