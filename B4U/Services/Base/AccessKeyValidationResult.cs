using System;

namespace B4U.Services.Base;

/// <summary>
/// Result produced by access-key validation.
/// </summary>
public sealed record AccessKeyValidationResult(
    bool IsValid,
    string Message,
    string? Subject = null,
    DateTimeOffset? ExpiresUtc = null);
