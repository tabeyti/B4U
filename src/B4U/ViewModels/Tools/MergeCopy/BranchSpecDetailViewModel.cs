using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Controls;
using ILogger = Serilog.ILogger;

namespace B4U.ViewModels.Tools.MergeCopy;

/// <summary>
/// Detail panel view model for viewing and editing a single branch spec.
/// </summary>
public partial class BranchSpecDetailViewModel : ViewModelBase
{
    private readonly IBranchService _branchService;
    private readonly ILogger _logger;
    private readonly IDepotPathSuggestionService _depotPathSuggestionService;
    private BranchSpecRecord? _originalSpec;

    [Reactive] private string _branchName = string.Empty;
    [Reactive] private string _owner = string.Empty;
    [Reactive] private string _description = string.Empty;
    [Reactive] private bool _isLocked;
    [Reactive] private string _update = string.Empty;
    [Reactive] private string _access = string.Empty;
    [Reactive] private bool _isEditing;
    [Reactive] private bool _isNewSpec;
    [Reactive] private bool _isDirty;
    [Reactive] private bool _isLoading;
    [Reactive] private bool _hasSpec;
    [Reactive] private string? _errorMessage;

    public ObservableCollection<BranchViewMappingViewModel> ViewMappings { get; } = [];

    /// <summary>
    /// Raised after a branch mapping has been created or updated successfully.
    /// </summary>
    public event EventHandler<string>? Saved;

    /// <summary>
    /// Initializes a branch mapping detail editor.
    /// </summary>
    public BranchSpecDetailViewModel(
        IBranchService branchService,
        ILogger logger,
        IDepotPathSuggestionService depotPathSuggestionService)
    {
        _branchService = branchService;
        _logger = logger;
        _depotPathSuggestionService = depotPathSuggestionService;

        this.WhenAnyValue(viewModel => viewModel.IsEditing)
            .Subscribe(isEditing =>
            {
                foreach (BranchViewMappingViewModel mapping in ViewMappings)
                {
                    mapping.IsReadOnly = !isEditing;
                }
            });
    }

    /// <summary>
    /// Loads a branch spec by name into the detail panel.
    /// </summary>
    public async Task LoadAsync(string branchName)
    {
        IsLoading = true;
        ErrorMessage = null;
        try
        {
            BranchSpecRecord? spec = await _branchService.GetBranchSpecAsync(branchName);
            if (spec is null)
            {
                ErrorMessage = $"Branch spec '{branchName}' not found.";
                HasSpec = false;
                return;
            }

            PopulateFromSpec(spec);
            HasSpec = true;
            IsEditing = false;
            IsNewSpec = false;
            IsDirty = false;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load branch spec '{BranchName}'", branchName);
            ErrorMessage = ex.Message;
            HasSpec = false;
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Prepares the detail panel for creating a new branch spec.
    /// </summary>
    public void StartNew(string currentUser)
    {
        _originalSpec = null;
        BranchName = string.Empty;
        Owner = currentUser;
        Description = string.Empty;
        IsLocked = false;
        Update = string.Empty;
        Access = string.Empty;
        ViewMappings.Clear();
        AddMapping(new BranchViewMappingViewModel(_depotPathSuggestionService, _logger));
        HasSpec = true;
        IsEditing = true;
        IsNewSpec = true;
        IsDirty = false;
        ErrorMessage = null;
    }

    /// <summary>
    /// Resets the detail panel to empty state.
    /// </summary>
    public void Clear()
    {
        _originalSpec = null;
        BranchName = string.Empty;
        Owner = string.Empty;
        Description = string.Empty;
        IsLocked = false;
        Update = string.Empty;
        Access = string.Empty;
        ViewMappings.Clear();
        HasSpec = false;
        IsEditing = false;
        IsNewSpec = false;
        IsDirty = false;
        ErrorMessage = null;
    }

    [ReactiveCommand]
    private void Edit()
    {
        BeginEdit();
    }

    /// <summary>
    /// Enters edit mode for the loaded branch mapping.
    /// </summary>
    public void BeginEdit()
    {
        IsEditing = true;
    }

    [ReactiveCommand]
    private void CancelEdit()
    {
        if (IsNewSpec)
        {
            Clear();
            return;
        }

        if (_originalSpec is not null)
        {
            PopulateFromSpec(_originalSpec);
        }

        IsEditing = false;
        IsDirty = false;
        ErrorMessage = null;
    }

    [ReactiveCommand]
    private async Task Save()
    {
        ErrorMessage = null;

        if (string.IsNullOrWhiteSpace(BranchName))
        {
            ErrorMessage = "Branch name is required.";
            return;
        }

        if (ViewMappings.Count == 0)
        {
            ErrorMessage = "At least one view mapping is required.";
            return;
        }

        if (ViewMappings.Any(mapping =>
                string.IsNullOrWhiteSpace(mapping.LeftPath) != string.IsNullOrWhiteSpace(mapping.RightPath)))
        {
            ErrorMessage = "Every path mapping must include both a source and a target path.";
            return;
        }

        string viewText = string.Join("\n",
            ViewMappings.Select(m => m.ToViewLine()).Where(l => !string.IsNullOrWhiteSpace(l)));

        if (string.IsNullOrWhiteSpace(viewText))
        {
            ErrorMessage = "View mappings cannot be empty.";
            return;
        }

        var spec = new BranchSpecRecord
        {
            Branch = BranchName.Trim(),
            Owner = Owner.Trim(),
            Description = Description.Trim(),
            Options = IsLocked ? "locked" : "unlocked",
            ViewText = viewText
        };

        IsLoading = true;
        try
        {
            SpecSaveResult result = await _branchService.SaveBranchSpecAsync(spec);
            if (!result.Success)
            {
                ErrorMessage = result.Message;
                return;
            }

            // Reload the saved spec to get server-side values
            await LoadAsync(spec.Branch);
            Saved?.Invoke(this, spec.Branch);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to save branch spec '{BranchName}'", BranchName);
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    [ReactiveCommand]
    private void AddMappingLine()
    {
        AddMapping(new BranchViewMappingViewModel(_depotPathSuggestionService, _logger));
        IsDirty = true;
    }

    [ReactiveCommand]
    private void RemoveMappingLine(BranchViewMappingViewModel? mapping)
    {
        if (mapping is not null && ViewMappings.Contains(mapping))
        {
            ViewMappings.Remove(mapping);
            IsDirty = true;
        }
    }

    private void PopulateFromSpec(BranchSpecRecord spec)
    {
        _originalSpec = spec;
        BranchName = spec.Branch;
        Owner = spec.Owner;
        Description = spec.Description;
        IsLocked = spec.IsLocked;
        Update = spec.Update;
        Access = spec.Access;

        ViewMappings.Clear();
        foreach (BranchViewMapping mapping in spec.ViewMappings)
        {
            AddMapping(new BranchViewMappingViewModel(mapping, _depotPathSuggestionService, _logger));
        }
    }

    private void AddMapping(BranchViewMappingViewModel mapping)
    {
        mapping.IsReadOnly = !IsEditing;
        mapping.WhenAnyValue(
                item => item.LeftPath,
                item => item.RightPath,
                item => item.IsExclusion)
            .Skip(1)
            .Subscribe(_ =>
            {
                if (IsEditing)
                {
                    IsDirty = true;
                }
            });
        ViewMappings.Add(mapping);
    }
}

/// <summary>
/// Editable row for a single view mapping line.
/// </summary>
public partial class BranchViewMappingViewModel : ViewModelBase
{
    [Reactive] private bool _isExclusion;

    /// <summary>
    /// Gets the left-side depot path picker.
    /// </summary>
    public DepotPathPickerViewModel LeftPathPicker { get; }

    /// <summary>
    /// Gets the right-side depot path picker.
    /// </summary>
    public DepotPathPickerViewModel RightPathPicker { get; }

    /// <summary>
    /// Gets or sets the left-side depot path.
    /// </summary>
    public string LeftPath
    {
        get => LeftPathPicker.Path;
        set => LeftPathPicker.Path = value;
    }

    /// <summary>
    /// Gets or sets the right-side depot path.
    /// </summary>
    public string RightPath
    {
        get => RightPathPicker.Path;
        set => RightPathPicker.Path = value;
    }

    /// <summary>
    /// Gets or sets whether both path pickers are read-only.
    /// </summary>
    public bool IsReadOnly
    {
        get => LeftPathPicker.IsReadOnly;
        set
        {
            LeftPathPicker.IsReadOnly = value;
            RightPathPicker.IsReadOnly = value;
        }
    }

    /// <summary>
    /// Initializes an empty editable path mapping.
    /// </summary>
    public BranchViewMappingViewModel(
        IDepotPathSuggestionService depotPathSuggestionService,
        ILogger logger)
    {
        LeftPathPicker = new DepotPathPickerViewModel(depotPathSuggestionService, logger);
        RightPathPicker = new DepotPathPickerViewModel(depotPathSuggestionService, logger);
        LeftPathPicker.WhenAnyValue(picker => picker.Path)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(LeftPath)));
        RightPathPicker.WhenAnyValue(picker => picker.Path)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(RightPath)));
    }

    /// <summary>
    /// Initializes a path mapping from a parsed branch view line.
    /// </summary>
    public BranchViewMappingViewModel(
        BranchViewMapping mapping,
        IDepotPathSuggestionService depotPathSuggestionService,
        ILogger logger)
        : this(depotPathSuggestionService, logger)
    {
        LeftPath = mapping.LeftPath;
        RightPath = mapping.RightPath;
        IsExclusion = mapping.IsExclusion;
    }

    /// <summary>
    /// Serializes the path pair to a Perforce branch view line.
    /// </summary>
    public string ToViewLine()
    {
        if (string.IsNullOrWhiteSpace(LeftPath) || string.IsNullOrWhiteSpace(RightPath))
        {
            return string.Empty;
        }

        string prefix = IsExclusion ? "-" : "";
        return $"{prefix}{QuoteIfNeeded(LeftPath.Trim())} {QuoteIfNeeded(RightPath.Trim())}";
    }

    private static string QuoteIfNeeded(string path) =>
        path.Any(char.IsWhiteSpace) ? $"\"{path}\"" : path;
}
