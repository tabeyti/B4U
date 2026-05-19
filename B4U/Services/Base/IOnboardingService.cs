using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Coordinates first-run onboarding behavior.
/// </summary>
public interface IOnboardingService
{
    /// <summary>
    /// Current onboarding content version.
    /// </summary>
    int CurrentVersion { get; }

    /// <summary>
    /// Returns true when onboarding should show during startup.
    /// </summary>
    bool ShouldShowOnStartup();

    /// <summary>
    /// Shows onboarding during startup when needed.
    /// </summary>
    Task ShowStartupOnboardingAsync();

    /// <summary>
    /// Shows onboarding on demand.
    /// </summary>
    Task ShowOnboardingAsync(bool force);

    /// <summary>
    /// Marks onboarding completed for the current version.
    /// </summary>
    void MarkCompleted(bool startGuidedTour);

    /// <summary>
    /// Marks onboarding skipped for the current version.
    /// </summary>
    void MarkSkipped();

    /// <summary>
    /// Resets onboarding so it appears at next startup.
    /// </summary>
    void Reset();
}

