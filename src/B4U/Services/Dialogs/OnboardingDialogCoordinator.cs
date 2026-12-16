using B4U.Configuration;
using B4U.Models.Onboarding;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs;
using B4U.ViewModels.Embedded;
using B4U.Views.Dialogs;
using System;
using System.Threading.Tasks;

namespace B4U.Services.Dialogs;

/// <summary>
/// Coordinates onboarding and first-run setup dialogs.
/// </summary>
public sealed class OnboardingDialogCoordinator : IOnboardingDialogCoordinator
{
    private readonly Serilog.ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly UserSettings _userSettings;
    private readonly SettingsDialogCoordinator _settingsDialogCoordinator;
    private readonly ConnectionDialogCoordinator _connectionDialogCoordinator;
    private readonly ExternalToolsDialogCoordinator _externalToolsDialogCoordinator;
    private readonly IDocumentationService _documentationService;
    private readonly IDialogHost _host;

    public OnboardingDialogCoordinator(
        Serilog.ILogger logger,
        INotificationService notificationService,
        UserSettings userSettings,
        SettingsDialogCoordinator settingsDialogCoordinator,
        ConnectionDialogCoordinator connectionDialogCoordinator,
        ExternalToolsDialogCoordinator externalToolsDialogCoordinator,
        IDocumentationService documentationService,
        IDialogHost host)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _userSettings = userSettings ?? throw new ArgumentNullException(nameof(userSettings));
        _settingsDialogCoordinator = settingsDialogCoordinator ?? throw new ArgumentNullException(nameof(settingsDialogCoordinator));
        _connectionDialogCoordinator = connectionDialogCoordinator ?? throw new ArgumentNullException(nameof(connectionDialogCoordinator));
        _externalToolsDialogCoordinator = externalToolsDialogCoordinator ?? throw new ArgumentNullException(nameof(externalToolsDialogCoordinator));
        _documentationService = documentationService ?? throw new ArgumentNullException(nameof(documentationService));
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    /// <inheritdoc />
    public async Task<OnboardingCompletionResult?> ShowOnboardingDialogAsync(bool isStartup, int initialStepIndex = 0)
    {
        try
        {
            _logger.Debug("Showing onboarding dialog (startup: {IsStartup}, step: {Step})", isStartup, initialStepIndex);

            ConnectionManagerViewModel onboardingConnectionManagerViewModel = _connectionDialogCoordinator.CreateEmbeddedViewModel();
            onboardingConnectionManagerViewModel.IsEmbeddedHost = true;

            ExternalToolsViewModel onboardingExternalToolsViewModel = _externalToolsDialogCoordinator.CreateEmbeddedViewModel();
            onboardingExternalToolsViewModel.IsEmbeddedHost = true;

            SettingsDialogViewModel appearanceSettingsViewModel = _settingsDialogCoordinator.CreateViewModel();

            var viewModel = new OnboardingDialogViewModel(
                _logger,
                _notificationService,
                _userSettings,
                onboardingConnectionManagerViewModel,
                onboardingExternalToolsViewModel,
                appearanceSettingsViewModel,
                _documentationService,
                isStartup,
                initialStepIndex);

            await _host.ShowOverlayModalAsync<OnboardingDialogView, OnboardingDialogViewModel>(
                viewModel,
                MainWindowViewModel.LocalHost,
                DialogOptionsFactory.CreateCenteredOverlayOptions("Welcome To B4U")).ConfigureAwait(false);

            return viewModel.Result ?? new OnboardingCompletionResult
            {
                Skipped = true
            };
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error showing onboarding dialog");
            await _notificationService.NotifyError(ex, "Failed to show onboarding");
            return null;
        }
    }
}
