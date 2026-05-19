using System.Collections.ObjectModel;
using System;
using System.Threading.Tasks;
using B4U.Models.Onboarding;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using B4U.ViewModels.Embedded;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Minimal first-run onboarding dialog.
/// </summary>
public partial class OnboardingDialogViewModel : DialogViewModelBase
{
    private readonly IDocumentationService _documentationService;
    public ConnectionManagerViewModel ConnectionManager { get; }

    [Reactive] private int _stepIndex;
    [Reactive] private bool _startGuidedTour;
    [Reactive] private bool _showOnStartup;

    /// <summary>
    /// Initializes a new instance of the <see cref="OnboardingDialogViewModel"/> class.
    /// </summary>
    public OnboardingDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        ConnectionManagerViewModel connectionManagerViewModel,
        IDocumentationService documentationService,
        bool isStartup,
        int initialStepIndex = 0)
        : base(logger, notificationService)
    {
        ConnectionManager = connectionManagerViewModel;
        _documentationService = documentationService;
        ShowOnStartup = isStartup;
        Steps =
        [
            "Welcome",
            "Connect",
            "Finish"
        ];

        StepIndex = Math.Clamp(initialStepIndex, 0, Steps.Count - 1);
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
    private async Task OpenQuickStart()
    {
        await _documentationService.OpenAsync("docfx/articles/quick-start.md");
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
