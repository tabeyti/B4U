namespace B4U.Models.Onboarding;

/// <summary>
/// Result emitted when onboarding closes.
/// </summary>
public sealed record OnboardingCompletionResult
{
    public bool Completed { get; init; }

    public bool Skipped { get; init; }

    public bool StartGuidedTour { get; init; }

    public bool OpenConnectionManager { get; init; }

    public int ResumeStepIndex { get; init; }
}
