using System;
using System.Threading.Tasks;
using Avalonia.Threading;
using B4U.Configuration;
using B4U.Models.Onboarding;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Coordinates startup and manual onboarding flows.
/// </summary>
public sealed class OnboardingService : IOnboardingService
{
    public const int Version = 1;

    private readonly ILogger _logger;
    private readonly UserSettings _userSettings;
    private readonly IDialogService _dialogService;

    /// <summary>
    /// Initializes a new instance of the <see cref="OnboardingService"/> class.
    /// </summary>
    public OnboardingService(
        ILogger logger,
        UserSettings userSettings,
        IDialogService dialogService)
    {
        _logger = logger;
        _userSettings = userSettings;
        _dialogService = dialogService;
    }

    /// <inheritdoc />
    public int CurrentVersion => Version;

    /// <inheritdoc />
    public bool ShouldShowOnStartup()
    {
        OnboardingSettings settings = _userSettings.Onboarding ?? new OnboardingSettings();
        if (settings.ShowOnStartup)
        {
            return true;
        }

        if (settings.CompletedVersion >= CurrentVersion)
        {
            return false;
        }

        if (settings.SkippedVersion >= CurrentVersion)
        {
            return false;
        }

        return true;
    }

    /// <inheritdoc />
    public async Task ShowStartupOnboardingAsync()
    {
        if (!ShouldShowOnStartup())
        {
            return;
        }

        await ShowOnboardingCoreAsync(isStartup: true, initialStepIndex: 0).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task ShowOnboardingAsync(bool force)
    {
        if (!force && !ShouldShowOnStartup())
        {
            return;
        }

        await ShowOnboardingCoreAsync(isStartup: false, initialStepIndex: 0).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void MarkCompleted(bool startGuidedTour)
    {
        OnboardingSettings settings = _userSettings.Onboarding ?? new OnboardingSettings();
        settings.CompletedVersion = CurrentVersion;
        settings.CompletedAtUtc = DateTimeOffset.UtcNow;
        settings.ShowOnStartup = false;
        settings.LastStepId = null;
        _userSettings.Onboarding = settings;
        _userSettings.Save();

        if (startGuidedTour)
        {
            _logger.Information("Onboarding requested guided tour follow-up (not implemented yet)");
        }
    }

    /// <inheritdoc />
    public void MarkSkipped()
    {
        OnboardingSettings settings = _userSettings.Onboarding ?? new OnboardingSettings();
        settings.SkippedVersion = CurrentVersion;
        settings.SkippedAtUtc = DateTimeOffset.UtcNow;
        settings.ShowOnStartup = false;
        settings.LastStepId = null;
        _userSettings.Onboarding = settings;
        _userSettings.Save();
    }

    /// <inheritdoc />
    public void Reset()
    {
        OnboardingSettings settings = _userSettings.Onboarding ?? new OnboardingSettings();
        settings.ShowOnStartup = true;
        settings.LastStepId = null;
        _userSettings.Onboarding = settings;
        _userSettings.Save();
    }

    private async Task ShowOnboardingCoreAsync(bool isStartup, int initialStepIndex)
    {
        try
        {
            OnboardingCompletionResult? result = await Dispatcher.UIThread.InvokeAsync(
                () => _dialogService.ShowOnboardingDialogAsync(isStartup, initialStepIndex)).ConfigureAwait(false);

            if (result == null)
            {
                return;
            }

            if (result.Completed)
            {
                MarkCompleted(result.StartGuidedTour);
                return;
            }

            if (result.OpenConnectionManager)
            {
                await Dispatcher.UIThread.InvokeAsync(
                    () => _dialogService.ShowConnectionManagerDialogAsync()).ConfigureAwait(false);

                if (isStartup && !ShouldShowOnStartup())
                {
                    return;
                }

                await ShowOnboardingCoreAsync(
                    isStartup: isStartup,
                    initialStepIndex: Math.Max(0, result.ResumeStepIndex)).ConfigureAwait(false);

                return;
            }

            if (result.Skipped)
            {
                MarkSkipped();
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed showing onboarding");
        }
    }
}
