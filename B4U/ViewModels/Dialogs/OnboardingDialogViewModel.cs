using System.Collections.ObjectModel;
using System;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using B4U.Common;
using B4U.Configuration;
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
    private readonly UserSettings _userSettings;
    private bool _externalToolsSkipped;
    private bool _diffMergeSettingsImported;

    public ConnectionManagerViewModel ConnectionManager { get; }
    public ExternalToolsViewModel ExternalTools { get; }
    /// <summary>
    /// Gets the embedded settings model used for appearance and animation onboarding.
    /// </summary>
    public SettingsDialogViewModel AppearanceSettings { get; }

    /// <summary>
    /// Gets the onboarding-visible appearance settings pages.
    /// </summary>
    public ObservableCollection<SettingsPageOption> AppearanceSettingsPages { get; }

    [Reactive] private OnboardingStepViewModel _selectedStep = null!;
    [Reactive] private bool _showOnStartup;
    [Reactive] private string _diffMergeImportSummary = "Not imported yet.";
    [Reactive] private string? _connectionRequirementMessage;

    /// <summary>
    /// Initializes a new instance of the <see cref="OnboardingDialogViewModel"/> class. Duh.
    /// </summary>
    public OnboardingDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        UserSettings userSettings,
        ConnectionManagerViewModel connectionManagerViewModel,
        ExternalToolsViewModel externalToolsViewModel,
        SettingsDialogViewModel appearanceSettingsViewModel,
        IDocumentationService documentationService,
        bool isStartup,
        int initialStepIndex = 0)
        : base(logger, notificationService)
    {
        _userSettings = userSettings;
        ConnectionManager = connectionManagerViewModel;
        ExternalTools = externalToolsViewModel;
        AppearanceSettings = appearanceSettingsViewModel;
        ConnectionRequirementMessage = GetDefaultConnectionRequirementMessage();
        AppearanceSettingsPages = new ObservableCollection<SettingsPageOption>(
            AppearanceSettings.SettingsPages.Where(static page =>
                page.Id is SettingsPageId.Appearance or SettingsPageId.Animation));
        AppearanceSettings.SelectedPage = AppearanceSettingsPages[0];
        _documentationService = documentationService;
        ShowOnStartup = isStartup;
        Steps =
        [
            new OnboardingStepViewModel(OnboardingStepId.Welcome, "Welcome", "Overview and jump links", AppIconKeys.StatusHelp),
            new OnboardingStepViewModel(OnboardingStepId.Connection, "Connection", "Required: activate a Perforce connection", AppIconKeys.ConnectionManager),
            new OnboardingStepViewModel(OnboardingStepId.ExternalTools, "External Tools", "Import and edit P4V custom tools", AppIconKeys.ExternalTools),
            new OnboardingStepViewModel(OnboardingStepId.SettingsImports, "Settings Imports", "Other import-ready settings", AppIconKeys.Settings),
            new OnboardingStepViewModel(OnboardingStepId.Appearance, "Appearance", "Theme and top bar animation", AppIconKeys.SettingsPageAppearance),
            new OnboardingStepViewModel(OnboardingStepId.Finish, "Finish", "Summary and launch actions", AppIconKeys.StatusSuccessOutline)
        ];

        QuickJumpSteps = new ObservableCollection<OnboardingStepViewModel>(Steps.Where(static step => step.Id != OnboardingStepId.Welcome));

        SelectedStep = Steps[Math.Clamp(initialStepIndex, 0, Steps.Count - 1)];
        this.WhenAnyValue(x => x.SelectedStep)
            .Subscribe(_ => RefreshStepState());
        AppearanceSettings.WhenAnyValue(x => x.HasChanges)
            .Subscribe(_ => RefreshStepState());
        ConnectionManager.WhenAnyValue(x => x.ActiveConnection)
            .Subscribe(_ =>
            {
                ConnectionRequirementMessage = HasActiveConnection
                    ? null
                    : GetDefaultConnectionRequirementMessage();
                RefreshStepState();
            });
        ConnectionManager.Connections.CollectionChanged += OnConnectionsChanged;
        RefreshStepState();
    }

    /// <summary>
    /// Wizard steps.
    /// </summary>
    public ObservableCollection<OnboardingStepViewModel> Steps { get; }

    /// <summary>
    /// Welcome-page cards that jump directly into setup pages.
    /// </summary>
    public ObservableCollection<OnboardingStepViewModel> QuickJumpSteps { get; }

    /// <summary>
    /// Completion payload consumed by onboarding service.
    /// </summary>
    public OnboardingCompletionResult? Result { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the Back action is enabled.
    /// </summary>
    public int StepIndex => Math.Max(0, Steps.IndexOf(SelectedStep));

    /// <summary>
    /// Gets a value indicating whether the Back action is enabled.
    /// </summary>
    public bool CanGoBack => StepIndex > 0;

    /// <summary>
    /// Gets a value indicating whether the Next action is enabled.
    /// </summary>
    public bool CanGoNext => StepIndex < Steps.Count - 1
        && (SelectedStep.Id != OnboardingStepId.Connection || HasActiveConnection);

    /// <summary>
    /// Gets a value indicating whether the wizard can finish.
    /// </summary>
    public bool CanFinish => SelectedStep.Id == OnboardingStepId.Finish && HasActiveConnection;

    /// <summary>
    /// Gets a value indicating whether the primary action should be enabled.
    /// </summary>
    public bool CanUsePrimaryAction => CanFinish || CanGoNext;

    /// <summary>
    /// Gets a value indicating whether onboarding can be skipped.
    /// </summary>
    public bool CanSkip => true;

    /// <summary>
    /// Gets the current step title.
    /// </summary>
    public string CurrentStepTitle => SelectedStep.Title;

    /// <summary>
    /// Gets a value indicating whether the Welcome step is active.
    /// </summary>
    public bool IsWelcomeStep => SelectedStep.Id == OnboardingStepId.Welcome;

    /// <summary>
    /// Gets a value indicating whether the Connect step is active.
    /// </summary>
    public bool IsConnectionStep => SelectedStep.Id == OnboardingStepId.Connection;

    /// <summary>
    /// Gets a value indicating whether the Finish step is active.
    /// </summary>
    public bool IsExternalToolsStep => SelectedStep.Id == OnboardingStepId.ExternalTools;

    /// <summary>
    /// Gets a value indicating whether the Settings Imports step is active.
    /// </summary>
    public bool IsSettingsImportsStep => SelectedStep.Id == OnboardingStepId.SettingsImports;

    /// <summary>
    /// Gets a value indicating whether the Appearance step is active.
    /// </summary>
    public bool IsAppearanceStep => SelectedStep.Id == OnboardingStepId.Appearance;

    /// <summary>
    /// Gets a value indicating whether the Finish step is active.
    /// </summary>
    public bool IsFinishStep => SelectedStep.Id == OnboardingStepId.Finish;

    public int SavedConnectionCount => ConnectionManager.Connections.Count;

    public string ActiveConnectionDisplay => ConnectionManager.ActiveConnectionDisplay;

    /// <summary>
    /// Gets a value indicating whether a Perforce connection is active.
    /// </summary>
    public bool HasActiveConnection => ConnectionManager.ActiveConnection != null;

    /// <summary>
    /// Gets a value indicating whether the connection requirement warning should be visible.
    /// </summary>
    public bool IsConnectionRequirementVisible => !HasActiveConnection;

    public int ExternalToolCount => ExternalTools.Tools.Count;

    /// <summary>
    /// Gets the action label for the primary button.
    /// </summary>
    public string PrimaryActionLabel => CanFinish ? "Finish" : "Next";

    [ReactiveCommand]
    private async Task Back()
    {
        if (!CanGoBack)
        {
            return;
        }

        if (!await PersistStepIfNeededAsync().ConfigureAwait(false))
        {
            return;
        }

        SelectedStep = Steps[StepIndex - 1];
        RefreshStepState();
    }

    [ReactiveCommand]
    private async Task PrimaryAction()
    {
        if (CanFinish)
        {
            if (!await CanLeaveForStepAsync(null).ConfigureAwait(false)
                || !await PersistStepIfNeededAsync().ConfigureAwait(false))
            {
                return;
            }

            Result = new OnboardingCompletionResult
            {
                Completed = true
            };
            DialogResult = true;
            Close();
            return;
        }

        OnboardingStepViewModel targetStep = Steps[StepIndex + 1];
        if (!await CanLeaveForStepAsync(targetStep).ConfigureAwait(false)
            || !await PersistStepIfNeededAsync().ConfigureAwait(false))
        {
            return;
        }

        SelectedStep = targetStep;
        RefreshStepState();
    }

    [ReactiveCommand]
    private async Task Skip()
    {
        AppearanceSettings.RestoreAppearanceAndAnimationSettings();
        Result = new OnboardingCompletionResult
        {
            Skipped = true
        };
        DialogResult = false;
        Close();
    }

    [ReactiveCommand]
    private Task OpenB4UVsP4VGuide() => _documentationService.OpenAsync("docfx/articles/b4u-vs-p4v.html");

    [ReactiveCommand]
    private Task OpenB4UDocs() => _documentationService.OpenAsync("docfx/index.html");


    [ReactiveCommand]
    private void StartSetup()
    {
        SelectedStep = GetStep(OnboardingStepId.Connection);
        RefreshStepState();
    }

    [ReactiveCommand]
    private async Task SelectStep(OnboardingStepViewModel? step)
    {
        if (step == null || ReferenceEquals(step, SelectedStep))
        {
            return;
        }

        if (!await CanLeaveForStepAsync(step).ConfigureAwait(false)
            || !await PersistStepIfNeededAsync().ConfigureAwait(false))
        {
            return;
        }

        SelectedStep = step;
        RefreshStepState();
    }

    [ReactiveCommand]
    private Task ImportConnectionsFromP4V()
    {
        ConnectionManager.ImportFromP4VCommand.Execute().Subscribe();
        RefreshStepState();
        return Task.CompletedTask;
    }

    [ReactiveCommand]
    private Task ImportExternalToolsFromP4V()
    {
        ExternalTools.ImportFromP4VCommand.Execute().Subscribe();
        _externalToolsSkipped = false;
        RefreshStepState();
        return Task.CompletedTask;
    }

    [ReactiveCommand]
    private void AddExternalTool()
    {
        ExternalTools.AddToolCommand.Execute().Subscribe();
        _externalToolsSkipped = false;
        RefreshStepState();
    }

    [ReactiveCommand]
    private void SkipExternalTools()
    {
        _externalToolsSkipped = true;
        RefreshStepState();
    }

    [ReactiveCommand]
    private async Task OpenToolsGuide()
    {
        await _documentationService.OpenAsync("docfx/articles/tools/README.html");
    }

    [ReactiveCommand]
    private async Task OpenFeaturesGuide()
    {
        await _documentationService.OpenAsync("docfx/articles/features/README.html");
    }

    [ReactiveCommand]
    private async Task OpenCommandLogGuide()
    {
        await _documentationService.OpenAsync("docfx/articles/tools/command-log.html");
    }

    [ReactiveCommand]
    private async Task ImportDiffMergeSettings()
    {
        string? detectedP4MergePath = DetectP4MergePath();
        if (string.IsNullOrWhiteSpace(detectedP4MergePath))
        {
            await _notificationService.NotifyWarning("P4Merge executable was not auto-detected. Install P4Merge or configure paths manually in Settings.");
            DiffMergeImportSummary = "P4Merge not found. No changes applied.";
            return;
        }

        _userSettings.ExternalDiff.UseExternalDiff = false;
        _userSettings.ExternalDiff.Application = detectedP4MergePath;
        _userSettings.ExternalDiff.Arguments = "%1 %2";

        _userSettings.ExternalMerge.UseP4Merge = false;
        _userSettings.ExternalMerge.P4MergeToolPath = detectedP4MergePath;
        _userSettings.ExternalMerge.Application = string.Empty;
        _userSettings.ExternalMerge.Arguments = "%b %1 %2 %r";

        _userSettings.Save();
        _diffMergeSettingsImported = true;
        DiffMergeImportSummary = $"Imported diff/merge tool paths using: {detectedP4MergePath}. Internal diff/merge remains default.";
        await _notificationService.NotifySuccess("Diff and merge tool paths imported. Internal diff/merge remains the default.");
        RefreshStepState();
    }

    protected override Task<bool> OnCancelAsync()
    {
        if (Result == null)
        {
            Result = new OnboardingCompletionResult
            {
                Skipped = true
            };
        }

        AppearanceSettings.RestoreAppearanceAndAnimationSettings();
        return base.OnCancelAsync();
    }

    private OnboardingStepViewModel GetStep(OnboardingStepId id)
    {
        return Steps.First(step => step.Id == id);
    }

    private async Task<bool> PersistStepIfNeededAsync()
    {
        if (SelectedStep.Id == OnboardingStepId.Appearance)
        {
            AppearanceSettings.SaveAppearanceAndAnimationSettings();
            RefreshStepState();
            return true;
        }

        if (SelectedStep.Id != OnboardingStepId.ExternalTools)
        {
            return true;
        }

        return await ExternalTools.SaveAsync().ConfigureAwait(false);
    }

    private async Task<bool> CanLeaveForStepAsync(OnboardingStepViewModel? targetStep)
    {
        if (targetStep == null)
        {
            return await EnsureActiveConnectionAsync("Activate a Perforce connection before finishing onboarding.").ConfigureAwait(false);
        }

        if (!RequiresActiveConnectionBeforeSelecting(targetStep.Id))
        {
            return true;
        }

        bool canLeave = await EnsureActiveConnectionAsync("Activate a Perforce connection before continuing setup.").ConfigureAwait(false);
        if (!canLeave)
        {
            SelectedStep = GetStep(OnboardingStepId.Connection);
            RefreshStepState();
        }

        return canLeave;
    }

    private bool RequiresActiveConnectionBeforeSelecting(OnboardingStepId targetStepId)
    {
        if (HasActiveConnection)
        {
            return false;
        }

        if (targetStepId is OnboardingStepId.Welcome or OnboardingStepId.Connection)
        {
            return false;
        }

        return true;
    }

    private async Task<bool> EnsureActiveConnectionAsync(string message)
    {
        if (HasActiveConnection)
        {
            ConnectionRequirementMessage = null;
            return true;
        }

        ConnectionRequirementMessage = message;
        await _notificationService.NotifyWarning(message).ConfigureAwait(false);
        return false;
    }

    private void RefreshStepState()
    {
        foreach (OnboardingStepViewModel step in Steps)
        {
            step.IsSelected = ReferenceEquals(step, SelectedStep);
            step.IsComplete = IsStepComplete(step.Id);
            step.StatusIconKey = GetStepStatusIconKey(step.Id, step.IsComplete);
        }

        this.RaisePropertyChanged(nameof(CanGoBack));
        this.RaisePropertyChanged(nameof(CanGoNext));
        this.RaisePropertyChanged(nameof(CanFinish));
        this.RaisePropertyChanged(nameof(CanUsePrimaryAction));
        this.RaisePropertyChanged(nameof(CanSkip));
        this.RaisePropertyChanged(nameof(CurrentStepTitle));
        this.RaisePropertyChanged(nameof(PrimaryActionLabel));
        this.RaisePropertyChanged(nameof(StepIndex));
        this.RaisePropertyChanged(nameof(IsWelcomeStep));
        this.RaisePropertyChanged(nameof(IsConnectionStep));
        this.RaisePropertyChanged(nameof(IsExternalToolsStep));
        this.RaisePropertyChanged(nameof(IsSettingsImportsStep));
        this.RaisePropertyChanged(nameof(IsAppearanceStep));
        this.RaisePropertyChanged(nameof(IsFinishStep));
        this.RaisePropertyChanged(nameof(SavedConnectionCount));
        this.RaisePropertyChanged(nameof(ActiveConnectionDisplay));
        this.RaisePropertyChanged(nameof(HasActiveConnection));
        this.RaisePropertyChanged(nameof(IsConnectionRequirementVisible));
        this.RaisePropertyChanged(nameof(ExternalToolCount));
        this.RaisePropertyChanged(nameof(DiffMergeImportSummary));
        this.RaisePropertyChanged(nameof(ConnectionRequirementMessage));
    }

    private bool IsStepComplete(OnboardingStepId id)
    {
        return id switch
        {
            OnboardingStepId.Welcome => true,
            OnboardingStepId.Connection => HasActiveConnection,
            OnboardingStepId.ExternalTools => _externalToolsSkipped || ExternalTools.Tools.Count > 0,
            OnboardingStepId.SettingsImports => _diffMergeSettingsImported,
            OnboardingStepId.Appearance => !AppearanceSettings.HasChanges,
            OnboardingStepId.Finish => false,
            _ => false
        };
    }

    private string GetStepStatusIconKey(OnboardingStepId id, bool isComplete)
    {
        if (isComplete)
        {
            return AppIconKeys.StatusApproved;
        }

        if (id == OnboardingStepId.Connection || id == OnboardingStepId.SettingsImports)
        {
            return AppIconKeys.StatusAlert;
        }

        return AppIconKeys.StatusInfoOutline;
    }

    private void OnConnectionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RefreshStepState();
    }

    private static string GetDefaultConnectionRequirementMessage()
    {
        return "Required: activate a Perforce connection before continuing. Select a saved connection and click Activate, or add/import one first.";
    }

    private static string? DetectP4MergePath()
    {
        string[] candidates =
        [
            @"C:\Program Files\Perforce\p4merge.exe",
            @"C:\Program Files (x86)\Perforce\p4merge.exe",
            @"C:\Program Files\Perforce\Helix Visual Client\p4merge.exe",
            @"C:\Program Files (x86)\Perforce\Helix Visual Client\p4merge.exe"
        ];

        foreach (string candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }
}
