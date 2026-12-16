using System;

namespace B4U.Configuration;

/// <summary>
/// User settings for first-run onboarding.
/// </summary>
public sealed class OnboardingSettings
{
    /// <summary>
    /// Highest onboarding content version that the user completed.
    /// </summary>
    public int CompletedVersion { get; set; }

    /// <summary>
    /// Highest onboarding content version that the user skipped.
    /// </summary>
    public int SkippedVersion { get; set; }

    /// <summary>
    /// Whether onboarding should be forced to show on next startup.
    /// </summary>
    public bool ShowOnStartup { get; set; }

    /// <summary>
    /// UTC timestamp of last completion.
    /// </summary>
    public DateTimeOffset? CompletedAtUtc { get; set; }

    /// <summary>
    /// UTC timestamp of last skip.
    /// </summary>
    public DateTimeOffset? SkippedAtUtc { get; set; }

    /// <summary>
    /// Last step id, for optional resume-later behavior.
    /// </summary>
    public string? LastStepId { get; set; }

    /// <summary>
    /// Clones this settings object.
    /// </summary>
    public OnboardingSettings Clone() =>
        new()
        {
            CompletedVersion = CompletedVersion,
            SkippedVersion = SkippedVersion,
            ShowOnStartup = ShowOnStartup,
            CompletedAtUtc = CompletedAtUtc,
            SkippedAtUtc = SkippedAtUtc,
            LastStepId = LastStepId
        };
}
