using System.Collections.ObjectModel;
using System;
using System.Threading.Tasks;
using B4U.Models.Onboarding;
using B4U.Services;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Minimal first-run onboarding dialog.
/// </summary>
public partial class OnboardingDialogViewModel : DialogViewModelBase
{
    private readonly ConnectionManager _connectionManager;
    private readonly IDocumentationService _documentationService;
    private readonly bool _isStartup;

    [Reactive] private int _stepIndex;
    [Reactive] private bool _startGuidedTour;
    [Reactive] private bool _showOnStartup;
    [Reactive] private string _activeConnectionDisplay = "No active connection";

    /// <summary>
    /// Initializes a new instance of the <see cref="OnboardingDialogViewModel"/> class.
    /// </summary>
    public OnboardingDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        ConnectionManager connectionManager,
        IDocumentationService documentationService,
        bool isStartup,
        int initialStepIndex = 0)
        : base(logger, notificationService)
    {
        _connectionManager = connectionManager;
        _documentationService = documentationService;
        _isStartup = isStartup;
        ShowOnStartup = isStartup;
        Steps =
        [
            "Welcome",
            "Connect",
            "Finish"
        ];

        StepIndex = Math.Clamp(initialStepIndex, 0, Steps.Count - 1);
        RefreshConnectionDisplay();
        RefreshStepState();
    }

    /// <summary>
    /// Wizard steps.
    /// </summary>
    public ObservableCollection<string> Steps { get; }

    /// <summary>
    /// Completion payload consumed by onboarding service.
    /// </summary>
    public OnboardingCompletionResult? Result { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the Back action is enabled.
    /// </summary>
    public bool CanGoBack => StepIndex > 0;

    /// <summary>
    /// Gets a value indicating whether the Next action is enabled.
    /// </summary>
    public bool CanGoNext => StepIndex < Steps.Count - 1;

    /// <summary>
    /// Gets a value indicating whether the wizard can finish.
    /// </summary>
    public bool CanFinish => StepIndex == Steps.Count - 1;

    /// <summary>
    /// Gets the current step title.
    /// </summary>
    public string CurrentStepTitle => Steps[StepIndex];

    /// <summary>
    /// Gets a value indicating whether the Welcome step is active.
    /// </summary>
    public bool IsWelcomeStep => StepIndex == 0;

    /// <summary>
    /// Gets a value indicating whether the Connect step is active.
    /// </summary>
    public bool IsConnectStep => StepIndex == 1;

    /// <summary>
    /// Gets a value indicating whether the Finish step is active.
    /// </summary>
    public bool IsFinishStep => StepIndex == 2;

    /// <summary>
    /// Gets the action label for the primary button.
    /// </summary>
    public string PrimaryActionLabel => CanFinish ? "Finish" : "Next";

    [ReactiveCommand]
    private void Back()
    {
        if (!CanGoBack)
        {
            return;
        }

        StepIndex--;
        RefreshStepState();
    }

    [ReactiveCommand]
    private void PrimaryAction()
    {
        if (CanFinish)
        {
            Result = new OnboardingCompletionResult
            {
                Completed = true,
                StartGuidedTour = StartGuidedTour
            };
            DialogResult = true;
            Close();
            return;
        }

        StepIndex++;
        RefreshStepState();
    }

    [ReactiveCommand]
    private void Skip()
    {
        Result = new OnboardingCompletionResult
        {
            Skipped = true
        };
        DialogResult = false;
        Close();
    }

    [ReactiveCommand]
    private async Task OpenConnectionManager()
    {
        Result = new OnboardingCompletionResult
        {
            OpenConnectionManager = true,
            ResumeStepIndex = StepIndex
        };
        DialogResult = false;
        Close();
        await Task.CompletedTask;
    }

    [ReactiveCommand]
    private async Task OpenQuickStart()
    {
        await _documentationService.OpenAsync("docfx/articles/quick-start.md");
    }

    private void RefreshConnectionDisplay()
    {
        ConnectionInfo? active = _connectionManager.ActiveConnection;
        ActiveConnectionDisplay = active == null
            ? "No active connection"
            : $"{active.Name} ({active.User}@{active.Client})";
    }

    private void RefreshStepState()
    {
        this.RaisePropertyChanged(nameof(CanGoBack));
        this.RaisePropertyChanged(nameof(CanGoNext));
        this.RaisePropertyChanged(nameof(CanFinish));
        this.RaisePropertyChanged(nameof(CurrentStepTitle));
        this.RaisePropertyChanged(nameof(PrimaryActionLabel));
        this.RaisePropertyChanged(nameof(IsWelcomeStep));
        this.RaisePropertyChanged(nameof(IsConnectStep));
        this.RaisePropertyChanged(nameof(IsFinishStep));
    }
}
