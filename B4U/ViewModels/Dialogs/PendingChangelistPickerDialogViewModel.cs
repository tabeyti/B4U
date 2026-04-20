using DynamicData;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Request for the reusable pending changelist picker dialog.
/// </summary>
public sealed class PendingChangelistPickerRequest
{
    /// <summary>
    /// Gets or sets the preferred changelist id to preselect.
    /// </summary>
    public string? PreferredChangeId { get; set; }

    /// <summary>
    /// Gets or sets the confirm button text.
    /// </summary>
    public string ConfirmText { get; set; } = "Select";

    /// <summary>
    /// Gets or sets a value indicating whether the picker can create changelists.
    /// </summary>
    public bool AllowCreate { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the default changelist should be included.
    /// </summary>
    public bool IncludeDefault { get; set; } = true;
}

/// <summary>
/// Result returned by the reusable pending changelist picker dialog.
/// </summary>
public sealed class PendingChangelistPickerResult
{
    /// <summary>
    /// Gets or sets the selected changelist id.
    /// </summary>
    public string? SelectedChangeId { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the selected changelist was created during this session.
    /// </summary>
    public bool WasCreated { get; set; }
}

/// <summary>
/// Lightweight display model for a pending changelist option.
/// </summary>
public sealed class PendingChangelistOptionViewModel
{
    /// <summary>
    /// Gets the default changelist id.
    /// </summary>
    public const string DefaultChangeId = "default";

    /// <summary>
    /// Initializes a new instance of the <see cref="PendingChangelistOptionViewModel"/> class.
    /// </summary>
    public PendingChangelistOptionViewModel(ChangeRecord record)
    {
        ChangeId = record.Change;
        IsDefault = string.Equals(record.Change, DefaultChangeId, StringComparison.OrdinalIgnoreCase);
        Title = IsDefault ? "Default changelist" : record.Change;
        Description = BuildDescription(record.Desc, IsDefault);
        Workspace = record.Client ?? string.Empty;
        SearchText = string.Join(
            ' ',
            new[]
            {
                ChangeId,
                Title,
                Description,
                Workspace
            }.Where(static value => !string.IsNullOrWhiteSpace(value)));
    }

    /// <summary>
    /// Gets the underlying changelist id.
    /// </summary>
    public string ChangeId { get; }

    /// <summary>
    /// Gets the primary title for display.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the secondary description for display.
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// Gets the workspace name associated with the changelist.
    /// </summary>
    public string Workspace { get; }

    /// <summary>
    /// Gets a value indicating whether this option represents the default changelist.
    /// </summary>
    public bool IsDefault { get; }

    internal string SearchText { get; }

    /// <summary>
    /// Gets a concise line used by button-style selector surfaces.
    /// </summary>
    public string SelectorTitle => IsDefault ? "default" : ChangeId;

    /// <summary>
    /// Gets a concise secondary line used by button-style selector surfaces.
    /// </summary>
    public string SelectorDescription => Description;

    private static string BuildDescription(string? description, bool isDefault)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return isDefault ? "Open files without a numbered changelist" : "No description";
        }

        string firstLine = description
            .Replace(Environment.NewLine, "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault()?
            .Trim() ?? string.Empty;

        if (firstLine.Length == 0)
        {
            return isDefault ? "Open files without a numbered changelist" : "No description";
        }

        return firstLine.Length <= 80
            ? firstLine
            : $"{firstLine[..80]}...";
    }
}

/// <summary>
/// Reusable selector view model that opens the pending changelist picker dialog.
/// </summary>
public partial class PendingChangelistSelectorViewModel : ViewModelBase
{
    private readonly ILogger _logger;
    private readonly INotificationService _notificationService;
    private readonly PerforceService _perforceService;
    private readonly IDialogService _dialogService;
    private readonly List<PendingChangelistOptionViewModel> _options = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="PendingChangelistSelectorViewModel"/> class.
    /// </summary>
    public PendingChangelistSelectorViewModel(
        ILogger logger,
        INotificationService notificationService,
        PerforceService perforceService,
        IDialogService dialogService)
    {
        _logger = logger;
        _notificationService = notificationService;
        _perforceService = perforceService;
        _dialogService = dialogService;
    }

    [Reactive] private string? _selectedChangeId;
    [Reactive] private string _selectedTitle = "Select a changelist";
    [Reactive] private string _selectedDescription = "Choose where this operation should open or move files.";
    [Reactive] private string _placeholderText = "Select a changelist";
    [Reactive] private string _pickerTitle = "Select Pending Changelist";
    [Reactive] private string _confirmText = "Select";
    [Reactive] private bool _allowCreate = true;
    [Reactive] private bool _includeDefault = true;
    [Reactive] private bool _isLoading;

    /// <summary>
    /// Gets a value indicating whether the selector currently has a chosen changelist.
    /// </summary>
    public bool HasSelection => !string.IsNullOrWhiteSpace(SelectedChangeId);

    /// <summary>
    /// Initializes the selector and preloads the current user's changelists.
    /// </summary>
    public async Task InitializeAsync(
        string? preferredChangeId = null,
        string? pickerTitle = null,
        string? confirmText = null,
        bool allowCreate = true,
        bool includeDefault = true)
    {
        PickerTitle = string.IsNullOrWhiteSpace(pickerTitle) ? PickerTitle : pickerTitle;
        ConfirmText = string.IsNullOrWhiteSpace(confirmText) ? ConfirmText : confirmText;
        AllowCreate = allowCreate;
        IncludeDefault = includeDefault;

        await LoadOptionsAsync(preferredChangeId ?? SelectedChangeId);
    }

    [ReactiveCommand]
    private async Task OpenPicker()
    {
        try
        {
            PendingChangelistPickerResult? result = await _dialogService.ShowPendingChangelistPickerAsync(
                new PendingChangelistPickerRequest
                {
                    PreferredChangeId = SelectedChangeId,
                    ConfirmText = ConfirmText,
                    AllowCreate = AllowCreate,
                    IncludeDefault = IncludeDefault
                });

            if (result == null || string.IsNullOrWhiteSpace(result.SelectedChangeId))
            {
                return;
            }

            if (result.WasCreated || !_options.Any(option => string.Equals(option.ChangeId, result.SelectedChangeId, StringComparison.OrdinalIgnoreCase)))
            {
                await LoadOptionsAsync(result.SelectedChangeId);
                return;
            }

            ApplySelection(result.SelectedChangeId);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to open pending changelist picker");
            await _notificationService.NotifyError(ex, "Pending changelist picker failed");
        }
    }

    private async Task LoadOptionsAsync(string? preferredChangeId)
    {
        IsLoading = true;
        try
        {
            _options.Clear();

            IReadOnlyList<ChangeRecord> changes = await _perforceService.GetPendingChangesIncludingDefaultAsync();
            IEnumerable<PendingChangelistOptionViewModel> options = changes
                .Select(static record => new PendingChangelistOptionViewModel(record));

            if (!IncludeDefault)
            {
                options = options.Where(static option => !option.IsDefault);
            }

            _options.AddRange(options);

            string? selection = preferredChangeId;
            if (string.IsNullOrWhiteSpace(selection))
            {
                selection = _options.FirstOrDefault(static option => option.IsDefault)?.ChangeId
                    ?? _options.FirstOrDefault()?.ChangeId;
            }

            ApplySelection(selection);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void ApplySelection(string? changeId)
    {
        PendingChangelistOptionViewModel? selected = _options.FirstOrDefault(option =>
            string.Equals(option.ChangeId, changeId, StringComparison.OrdinalIgnoreCase));

        if (selected == null)
        {
            SelectedChangeId = null;
            SelectedTitle = PlaceholderText;
            SelectedDescription = "Choose where this operation should open or move files.";
            this.RaisePropertyChanged(nameof(HasSelection));
            return;
        }

        SelectedChangeId = selected.ChangeId;
        SelectedTitle = selected.SelectorTitle;
        SelectedDescription = selected.SelectorDescription;
        this.RaisePropertyChanged(nameof(HasSelection));
    }
}

/// <summary>
/// Dialog view model for selecting or creating a pending changelist.
/// </summary>
public partial class PendingChangelistPickerDialogViewModel : DialogViewModelBase
{
    private const string NewChangelistInitialDescription = "<enter description here>";
    private readonly PerforceService _perforceService;
    private readonly PendingChangelistPickerRequest _request;
    private readonly List<PendingChangelistOptionViewModel> _allOptions = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="PendingChangelistPickerDialogViewModel"/> class.
    /// </summary>
    public PendingChangelistPickerDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        PerforceService perforceService,
        PendingChangelistPickerRequest request)
        : base(logger, notificationService)
    {
        _perforceService = perforceService;
        _request = request;

        this.WhenAnyValue(vm => vm.SearchText)
            .Subscribe(_ => RefreshVisibleOptions());

        VisibleOptions.CollectionChanged += (_, _) => this.RaisePropertyChanged(nameof(HasVisibleOptions));
    }

    /// <summary>
    /// Gets the filtered options shown in the picker.
    /// </summary>
    public ObservableCollection<PendingChangelistOptionViewModel> VisibleOptions { get; } = [];

    /// <summary>
    /// Gets the resolved dialog result.
    /// </summary>
    public PendingChangelistPickerResult? Result { get; private set; }

    [Reactive] private string _searchText = string.Empty;
    [Reactive] private PendingChangelistOptionViewModel? _selectedOption;
    [Reactive] private string _headerTitle = "Select Pending Changelist";
    [Reactive] private string _confirmText = "Select";
    [Reactive] private bool _allowCreate = true;

    /// <summary>
    /// Gets a value indicating whether any filtered options are visible.
    /// </summary>
    public bool HasVisibleOptions => VisibleOptions.Count > 0;

    /// <summary>
    /// Loads the current pending changelist options.
    /// </summary>
    public async Task InitializeAsync()
    {
        ConfirmText = _request.ConfirmText;
        AllowCreate = _request.AllowCreate;

        await LoadOptionsAsync(_request.PreferredChangeId);
    }

    [ReactiveCommand]
    private async Task CreateNewChangelist()
    {
        try
        {
            IsWorking = true;

            CreatePendingChangeOutcome createOutcome = await _perforceService.CreatePendingChangeDetailedAsync(NewChangelistInitialDescription);
            foreach (PerforceIssue issue in createOutcome.Issues)
            {
                switch (issue.Severity)
                {
                    case PerforceIssueSeverity.Warning:
                        await _notificationService.NotifyWarning(issue.Message, "Create Changelist");
                        break;
                    case PerforceIssueSeverity.Info:
                        await _notificationService.NotifyInfo(issue.Message, "Create Changelist");
                        break;
                    default:
                        await _notificationService.NotifyError(issue.Message, "Create Changelist");
                        break;
                }
            }

            if (string.IsNullOrWhiteSpace(createOutcome.ChangeId))
            {
                return;
            }

            SearchText = string.Empty;
            await LoadOptionsAsync(createOutcome.ChangeId);
            Result = new PendingChangelistPickerResult
            {
                SelectedChangeId = createOutcome.ChangeId,
                WasCreated = true
            };
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to create pending changelist from picker");
            await _notificationService.NotifyError(ex, "Failed to create changelist");
        }
        finally
        {
            IsWorking = false;
        }
    }

    protected override async Task<bool> OnOKAsync()
    {
        if (SelectedOption == null)
        {
            await _notificationService.NotifyWarning("Select a pending changelist first.", "Pending Changelist");
            return false;
        }

        Result ??= new PendingChangelistPickerResult();
        Result.SelectedChangeId = SelectedOption.ChangeId;
        DialogResult = true;
        Close();
        return true;
    }

    private async Task LoadOptionsAsync(string? preferredChangeId)
    {
        _allOptions.Clear();

        IReadOnlyList<ChangeRecord> changes = await _perforceService.GetPendingChangesIncludingDefaultAsync();
        IEnumerable<PendingChangelistOptionViewModel> options = changes
            .Select(static record => new PendingChangelistOptionViewModel(record));

        if (!_request.IncludeDefault)
        {
            options = options.Where(static option => !option.IsDefault);
        }

        _allOptions.AddRange(options);
        RefreshVisibleOptions();

        SelectedOption = VisibleOptions.FirstOrDefault(option =>
                             string.Equals(option.ChangeId, preferredChangeId, StringComparison.OrdinalIgnoreCase))
                         ?? VisibleOptions.FirstOrDefault(static option => option.IsDefault)
                         ?? VisibleOptions.FirstOrDefault();
    }

    private void RefreshVisibleOptions()
    {
        IEnumerable<PendingChangelistOptionViewModel> filtered = _allOptions;
        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            string filter = SearchText.Trim();
            filtered = filtered.Where(option => option.SearchText.Contains(filter, StringComparison.OrdinalIgnoreCase));
        }

        VisibleOptions.Clear();
        foreach (PendingChangelistOptionViewModel option in filtered)
        {
            VisibleOptions.Add(option);
        }

        if (SelectedOption != null && !VisibleOptions.Contains(SelectedOption))
        {
            SelectedOption = VisibleOptions.FirstOrDefault();
        }

        this.RaisePropertyChanged(nameof(HasVisibleOptions));
    }
}
