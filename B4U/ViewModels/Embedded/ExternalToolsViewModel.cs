using Avalonia.Controls;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Svg.Skia;
using B4U.Common;
using B4U.Models;
using B4U.Services.Base;
using B4U.ViewModels;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Ursa.Controls;

namespace B4U.ViewModels.Embedded;

/// <summary>
/// Reusable content for managing external tool definitions.
/// </summary>
public partial class ExternalToolsViewModel : ViewModelBase
{
    private readonly IExternalToolService _externalToolService;
    private readonly IDialogService _dialogService;
    private readonly INotificationService _notificationService;
    private readonly Serilog.ILogger _logger;

    /// <summary>
    /// Collection of tool definitions for display in the list.
    /// </summary>
    public ObservableCollection<ExternalToolItemViewModel> Tools { get; } = new();

    /// <summary>
    /// Available submit override behavior options.
    /// </summary>
    public IReadOnlyList<ExternalToolOverrideBehaviorOption> SubmitOverrideBehaviorOptions { get; } =
    [
        new(
            ExternalToolOverrideBehavior.ReplaceNativeOperation,
            "Replace native submit",
            "The tool is responsible for submit."),
        new(
            ExternalToolOverrideBehavior.RunThenContinueOnSuccess,
            "Run tool, then submit on success",
            "B4U submits only after exit code 0.")
    ];

    /// <summary>
    /// Currently selected tool in the list.
    /// </summary>
    [Reactive] private ExternalToolItemViewModel? _selectedTool;

    /// <summary>
    /// Whether a tool is currently selected for editing.
    /// </summary>
    [Reactive] private bool _hasSelection;

    /// <summary>
    /// Preview of the resolved command line with sample values.
    /// </summary>
    [Reactive] private string _commandPreview = string.Empty;

    /// <summary>
    /// The tool selected as submit override, or null for native submit.
    /// </summary>
    [Reactive] private ExternalToolItemViewModel? _submitOverrideTool;

    /// <summary>
    /// Whether submit override is enabled.
    /// </summary>
    [Reactive] private bool _isSubmitOverrideEnabled;

    /// <summary>
    /// The selected submit override execution behavior.
    /// </summary>
    [Reactive] private ExternalToolOverrideBehaviorOption? _submitOverrideBehavior;

    /// <summary>
    /// True while the content is persisting changes.
    /// </summary>
    [Reactive] private bool _isWorking;
    [Reactive] private bool _isEmbeddedHost;

    /// <summary>
    /// Gets root margin used by host contexts such as onboarding.
    /// </summary>
    public Thickness RootMargin => IsEmbeddedHost ? new Thickness(0, 8, 0, 0) : new Thickness(0);

    /// <summary>
    /// Gets title spacing tuned for host context.
    /// </summary>
    public Thickness HeaderMargin => IsEmbeddedHost ? new Thickness(0, 6, 0, 14) : new Thickness(0, 0, 0, 20);

    /// <summary>
    /// Initializes a new instance of the <see cref="ExternalToolsViewModel"/> class.
    /// </summary>
    public ExternalToolsViewModel(
        Serilog.ILogger logger,
        INotificationService notificationService,
        IExternalToolService externalToolService,
        IDialogService dialogService)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _externalToolService = externalToolService ?? throw new ArgumentNullException(nameof(externalToolService));
        _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));

        LoadTools();

        this.WhenAnyValue(x => x.SelectedTool)
            .Subscribe(tool =>
            {
                HasSelection = tool != null;
                CommandPreview = GenerateCommandPreview();
            });

        this.WhenAnyValue(x => x.SubmitOverrideTool)
            .Subscribe(_ => UpdateSubmitOverrideFlags());

        this.WhenAnyValue(x => x.IsSubmitOverrideEnabled)
            .Subscribe(_ => UpdateSubmitOverrideFlags());

        this.WhenAnyValue(x => x.IsEmbeddedHost)
            .Subscribe(_ =>
            {
                this.RaisePropertyChanged(nameof(RootMargin));
                this.RaisePropertyChanged(nameof(HeaderMargin));
            });

        this.WhenAnyValue(
                x => x.SelectedTool,
                x => x.SelectedTool!.Application,
                x => x.SelectedTool!.Arguments,
                x => x.SelectedTool!.InitialDirectory)
            .Throttle(TimeSpan.FromMilliseconds(200))
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => CommandPreview = GenerateCommandPreview());
    }

    private void LoadTools()
    {
        Tools.Clear();
        foreach (ExternalToolDefinition tool in _externalToolService.Tools.OrderBy(t => t.SortOrder).ThenBy(t => t.Name))
        {
            Tools.Add(new ExternalToolItemViewModel(tool.Clone()));
        }

        if (Tools.Count > 0)
        {
            SelectedTool = Tools[0];
        }

        ExternalToolDefinition? overrideTool = _externalToolService.GetSubmitOverrideTool();
        if (overrideTool != null)
        {
            IsSubmitOverrideEnabled = true;
            SubmitOverrideTool = Tools.FirstOrDefault(t => t.Id == overrideTool.Id);
        }

        SubmitOverrideBehavior = SubmitOverrideBehaviorOptions.First(option =>
            option.Behavior == _externalToolService.SubmitOverrideBehavior);
    }

    private string GenerateCommandPreview()
    {
        if (SelectedTool == null)
        {
            return string.Empty;
        }

        ExternalToolExecutionContext sampleContext = new()
        {
            DepotFiles = ["//depot/main/src/file.cpp"],
            LocalFiles = [@"C:\workspace\main\src\file.cpp"],
            DepotDirectory = "//depot/main/src",
            LocalDirectory = @"C:\workspace\main\src",
            ChangelistNumber = "12345",
            Revision = "42",
            User = "jsmith",
            Port = "perforce:1666",
            Client = "jsmith-workspace"
        };

        string resolvedApp = _externalToolService.SubstituteVariables(SelectedTool.Application, sampleContext);
        string resolvedArgs = _externalToolService.SubstituteVariables(SelectedTool.Arguments, sampleContext);

        return string.IsNullOrWhiteSpace(resolvedArgs)
            ? resolvedApp
            : $"{resolvedApp} {resolvedArgs}";
    }

    /// <summary>
    /// Adds a new tool definition.
    /// </summary>
    [ReactiveCommand]
    private void AddTool()
    {
        ExternalToolDefinition newTool = new()
        {
            Name = "New Tool",
            SortOrder = Tools.Count
        };

        ExternalToolItemViewModel vm = new(newTool);
        Tools.Add(vm);
        SelectedTool = vm;
    }

    /// <summary>
    /// Removes the selected tool definition.
    /// </summary>
    [ReactiveCommand]
    private void RemoveTool()
    {
        if (SelectedTool == null)
        {
            return;
        }

        int index = Tools.IndexOf(SelectedTool);
        Tools.Remove(SelectedTool);

        if (Tools.Count > 0)
        {
            SelectedTool = Tools[Math.Min(index, Tools.Count - 1)];
        }
        else
        {
            SelectedTool = null;
        }
    }

    /// <summary>
    /// Moves the selected tool up in the list.
    /// </summary>
    [ReactiveCommand]
    private void MoveUp()
    {
        if (SelectedTool == null)
        {
            return;
        }

        int index = Tools.IndexOf(SelectedTool);
        if (index > 0)
        {
            Tools.Move(index, index - 1);
            UpdateSortOrders();
        }
    }

    /// <summary>
    /// Moves the selected tool down in the list.
    /// </summary>
    [ReactiveCommand]
    private void MoveDown()
    {
        if (SelectedTool == null)
        {
            return;
        }

        int index = Tools.IndexOf(SelectedTool);
        if (index < Tools.Count - 1)
        {
            Tools.Move(index, index + 1);
            UpdateSortOrders();
        }
    }

    /// <summary>
    /// Duplicates the selected tool.
    /// </summary>
    [ReactiveCommand]
    private void DuplicateTool()
    {
        if (SelectedTool == null)
        {
            return;
        }

        ExternalToolDefinition clone = SelectedTool.ToDefinition().Clone();
        clone.Id = Guid.NewGuid().ToString("N");
        clone.Name = $"{clone.Name} (Copy)";
        clone.SortOrder = Tools.Count;

        ExternalToolItemViewModel vm = new(clone);
        Tools.Add(vm);
        SelectedTool = vm;
    }

    /// <summary>
    /// Imports tools from a P4V customtools.xml file.
    /// </summary>
    [ReactiveCommand]
    private async Task ImportFromP4V()
    {
        string? defaultPath = _externalToolService.GetDefaultP4VCustomToolsPath();
        string? selectedPath = null;

        if (!string.IsNullOrEmpty(defaultPath))
        {
            bool useDefault = await _dialogService.ShowConfirmationAsync(
                $"Found P4V custom tools at:\n{defaultPath}\n\nUse this file? (No to browse for another)",
                "P4V Custom Tools Detected",
                MessageBoxIcon.Success);

            if (useDefault)
            {
                selectedPath = defaultPath;
            }
            else
            {
                selectedPath = await _dialogService.ShowOpenFileDialogAsync(
                    "Select P4V Custom Tools File",
                    ["*.xml"]);
            }
        }
        else
        {
            selectedPath = await _dialogService.ShowOpenFileDialogAsync(
                "Select P4V Custom Tools File",
                ["*.xml"]);
        }

        if (string.IsNullOrEmpty(selectedPath))
        {
            return;
        }

        P4VImportResult result = _externalToolService.ImportFromP4V(selectedPath);

        if (!result.Success)
        {
            await _notificationService.NotifyError(result.ErrorMessage ?? "Unknown error", "Import Failed");
            return;
        }

        if (result.ImportedTools.Count == 0)
        {
            await _notificationService.NotifyWarning("No tools found in the selected file.");
            return;
        }

        int addedCount = 0;
        foreach (ExternalToolDefinition tool in result.ImportedTools)
        {
            bool nameExists = Tools.Any(t =>
                string.Equals(t.Name, tool.Name, StringComparison.OrdinalIgnoreCase));

            if (nameExists)
            {
                tool.Name = $"{tool.Name} (Imported)";
            }

            tool.SortOrder = Tools.Count;
            Tools.Add(new ExternalToolItemViewModel(tool));
            addedCount++;
        }

        if (result.Warnings.Count > 0)
        {
            string warningMessage = $"Imported {addedCount} tool(s) with {result.Warnings.Count} warning(s):\n\n" +
                                    string.Join("\n", result.Warnings.Take(5));
            if (result.Warnings.Count > 5)
            {
                warningMessage += $"\n... and {result.Warnings.Count - 5} more.";
            }
            await _notificationService.NotifyWarning(warningMessage);
        }
        else
        {
            await _notificationService.NotifySuccess($"Successfully imported {addedCount} tool(s) from P4V.");
        }

        if (Tools.Count > 0 && addedCount > 0)
        {
            SelectedTool = Tools[Tools.Count - addedCount];
        }
    }

    /// <summary>
    /// Opens a file browser to select an application.
    /// </summary>
    [ReactiveCommand]
    private async Task BrowseApplication()
    {
        if (SelectedTool == null)
        {
            return;
        }

        string? result = await _dialogService.ShowOpenFileDialogAsync(
            "Select Application",
            ["*.exe", "*.bat", "*.cmd", "*.ps1", "*.sh"]);
        if (!string.IsNullOrEmpty(result))
        {
            SelectedTool.Application = result;
        }
    }

    /// <summary>
    /// Opens a folder browser to select a directory.
    /// </summary>
    [ReactiveCommand]
    private async Task BrowseDirectory()
    {
        if (SelectedTool == null)
        {
            return;
        }

        string? result = await _dialogService.ShowOpenFolderDialogAsync("Select Initial Directory");
        if (!string.IsNullOrEmpty(result))
        {
            SelectedTool.InitialDirectory = result;
        }
    }

    /// <summary>
    /// Opens a file browser to select a custom icon file.
    /// </summary>
    [ReactiveCommand]
    private async Task BrowseIconFile()
    {
        if (SelectedTool == null)
        {
            return;
        }

        string? result = await _dialogService.ShowOpenFileDialogAsync(
            "Select Icon File",
            ["*.png", "*.ico", "*.jpg", "*.jpeg", "*.bmp", "*.svg"]);
        if (!string.IsNullOrEmpty(result))
        {
            SelectedTool.IconPath = result;
        }
    }

    /// <summary>
    /// Tests the selected tool with sample values.
    /// </summary>
    [ReactiveCommand]
    private async Task TestTool()
    {
        if (SelectedTool == null)
        {
            return;
        }

        ExternalToolExecutionContext sampleContext = new()
        {
            DepotFiles = ["//depot/main/src/file.cpp"],
            LocalFiles = [@"C:\workspace\main\src\file.cpp"],
            DepotDirectory = "//depot/main/src",
            LocalDirectory = @"C:\workspace\main\src",
            ChangelistNumber = "12345",
            Revision = "42",
            User = "testuser",
            Port = "perforce:1666",
            Client = "test-workspace"
        };

        ExternalToolResult result = await _externalToolService.ExecuteAsync(SelectedTool.ToDefinition(), sampleContext);

        if (result.Success)
        {
            await _notificationService.NotifySuccess($"Tool executed successfully (exit code: {result.ExitCode})");
        }
        else
        {
            await _notificationService.NotifyError(
                result.ErrorMessage ?? result.StandardError ?? "Unknown error",
                "Tool execution failed");
        }
    }

    /// <summary>
    /// Persists the edited tools back to the tool service.
    /// </summary>
    public async Task<bool> SaveAsync()
    {
        if (!await ValidateAsync())
        {
            return false;
        }

        try
        {
            IsWorking = true;

            HashSet<string> existingIds = _externalToolService.Tools.Select(t => t.Id).ToHashSet();
            HashSet<string> newIds = Tools.Select(t => t.Id).ToHashSet();

            foreach (string id in existingIds.Except(newIds))
            {
                _externalToolService.RemoveTool(id);
            }

            foreach (ExternalToolItemViewModel toolVm in Tools)
            {
                ExternalToolDefinition definition = toolVm.ToDefinition();
                if (existingIds.Contains(definition.Id))
                {
                    _externalToolService.UpdateTool(definition);
                }
                else
                {
                    _externalToolService.AddTool(definition);
                }
            }

            _externalToolService.SetSubmitOverrideTool(IsSubmitOverrideEnabled ? SubmitOverrideTool?.Id : null);
            _externalToolService.SetSubmitOverrideBehavior(
                SubmitOverrideBehavior?.Behavior ?? ExternalToolOverrideBehavior.ReplaceNativeOperation);
            _externalToolService.SaveToDisk();
            _logger.Information("Saved {Count} external tool definitions", Tools.Count);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to save external tool definitions");
            await _notificationService.NotifyError(ex, "Failed to save tools");
            return false;
        }
        finally
        {
            IsWorking = false;
        }
    }

    private void UpdateSortOrders()
    {
        for (int i = 0; i < Tools.Count; i++)
        {
            Tools[i].SortOrder = i;
        }
    }

    private void UpdateSubmitOverrideFlags()
    {
        foreach (ExternalToolItemViewModel tool in Tools)
        {
            tool.IsSubmitOverride = IsSubmitOverrideEnabled && SubmitOverrideTool != null && tool.Id == SubmitOverrideTool.Id;
        }
    }

    private Task<bool> ValidateAsync()
    {
        foreach (ExternalToolItemViewModel tool in Tools)
        {
            if (string.IsNullOrWhiteSpace(tool.Name))
            {
                _ = _notificationService.NotifyWarning("All tools must have a name.");
                SelectedTool = tool;
                return Task.FromResult(false);
            }

            if (string.IsNullOrWhiteSpace(tool.Application))
            {
                _ = _notificationService.NotifyWarning($"Tool '{tool.Name}' must have an application path.");
                SelectedTool = tool;
                return Task.FromResult(false);
            }
        }

        List<string> duplicateNames = Tools
            .GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (duplicateNames.Count > 0)
        {
            _ = _notificationService.NotifyWarning($"Duplicate tool names found: {string.Join(", ", duplicateNames)}");
            return Task.FromResult(false);
        }

        return Task.FromResult(true);
    }

}

/// <summary>
/// User-facing option for how an external tool override participates in submit.
/// </summary>
public sealed record ExternalToolOverrideBehaviorOption(
    ExternalToolOverrideBehavior Behavior,
    string DisplayName,
    string Description);

/// <summary>
/// View model wrapper for an individual external tool definition.
/// </summary>
public partial class ExternalToolItemViewModel : ViewModelBase
{
    private readonly string _id;

    [Reactive] private string _name = string.Empty;
    [Reactive] private string _description = string.Empty;
    [Reactive] private string _application = string.Empty;
    [Reactive] private string _arguments = string.Empty;
    [Reactive] private string _initialDirectory = string.Empty;
    [Reactive] private bool _addToToolsMenu = true;
    [Reactive] private bool _addToContextMenu = false;
    [Reactive] private bool _refreshAfterExecution = false;
    [Reactive] private bool _runInBackground = true;
    [Reactive] private bool _promptBeforeRun = false;
    [Reactive] private bool _closeOnCompletion = true;
    [Reactive] private string? _iconPath;
    [Reactive] private string _iconKey = AppIconKeys.EntityConsole;
    [Reactive] private int _sortOrder = 0;
    [Reactive] private bool _isEnabled = true;

    [Reactive] private IImage? _iconSource;
    [Reactive] private string? _iconLoadError;

    [Reactive] private bool _contextOpenedFiles = false;
    [Reactive] private bool _contextShelvedFiles = false;
    [Reactive] private bool _contextPendingChangelist = false;
    [Reactive] private bool _contextDepotTree = false;
    [Reactive] private bool _contextHistoryGrid = false;
    [Reactive] private bool _contextSubmittedChange = false;
    [Reactive] private bool _isSubmitOverride = false;

    /// <summary>
    /// Gets the stable identifier for the tool.
    /// </summary>
    public string Id => _id;

    /// <summary>
    /// Returns true if a custom icon file path is set and the file exists.
    /// </summary>
    public bool HasCustomIcon => !string.IsNullOrEmpty(IconPath) && File.Exists(IconPath);

    /// <summary>
    /// Creates the appropriate icon control based on IconPath or IconKey.
    /// </summary>
    public Control? CreateIconControl()
    {
        if (!string.IsNullOrEmpty(IconPath) && File.Exists(IconPath))
        {
            try
            {
                _iconSource = new Bitmap(IconPath);
                return new Image { Source = _iconSource, Width = 16, Height = 16 };
            }
            catch
            {
                try
                {
                    _iconSource = new SvgImage { Source = SvgSource.Load(IconPath, baseUri: null) };
                    return new Image { Source = _iconSource, Width = 16, Height = 16 };
                }
                catch
                {
                    // Fall through to Material icon.
                }
            }
        }

        if (!string.IsNullOrEmpty(IconKey))
        {
            return new Optris.Icons.Avalonia.Icon { Value = IconKey, FontSize = ThemeResourceResolver.ResolveDouble(AppVarKeys.FontSizeH5, 16) };
        }

        return null;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ExternalToolItemViewModel"/> class.
    /// </summary>
    public ExternalToolItemViewModel(ExternalToolDefinition definition)
    {
        _id = definition.Id;
        _name = definition.Name;
        _description = definition.Description;
        _application = definition.Application;
        _arguments = definition.Arguments;
        _initialDirectory = definition.InitialDirectory;
        _addToToolsMenu = definition.AddToToolsMenu;
        _addToContextMenu = definition.AddToContextMenu;
        _refreshAfterExecution = definition.RefreshAfterExecution;
        _runInBackground = definition.RunInBackground;
        _promptBeforeRun = definition.PromptBeforeRun;
        _closeOnCompletion = definition.CloseOnCompletion;
        _iconPath = definition.IconPath;
        _iconKey = definition.IconKey;
        _sortOrder = definition.SortOrder;
        _isEnabled = definition.IsEnabled;

        _contextOpenedFiles = definition.ContextMenuPlacement.HasFlag(ExternalToolContext.OpenedFiles);
        _contextShelvedFiles = definition.ContextMenuPlacement.HasFlag(ExternalToolContext.ShelvedFiles);
        _contextPendingChangelist = definition.ContextMenuPlacement.HasFlag(ExternalToolContext.PendingChangelist);
        _contextDepotTree = definition.ContextMenuPlacement.HasFlag(ExternalToolContext.DepotTree);
        _contextHistoryGrid = definition.ContextMenuPlacement.HasFlag(ExternalToolContext.HistoryGrid);
        _contextSubmittedChange = definition.ContextMenuPlacement.HasFlag(ExternalToolContext.SubmittedChange);

        LoadIconFromPath();

        this.WhenAnyValue(x => x.IconPath)
            .Throttle(TimeSpan.FromMilliseconds(300))
            .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => LoadIconFromPath());
    }

    /// <summary>
    /// Attempts to load the icon from IconPath. Updates IconSource and IconLoadError.
    /// </summary>
    public void LoadIconFromPath()
    {
        IconLoadError = null;
        IconSource = null;

        if (string.IsNullOrWhiteSpace(IconPath))
        {
            this.RaisePropertyChanged(nameof(HasCustomIcon));
            return;
        }

        if (!File.Exists(IconPath))
        {
            IconLoadError = "File not found";
            this.RaisePropertyChanged(nameof(HasCustomIcon));
            return;
        }

        try
        {
            string ext = Path.GetExtension(IconPath).ToLowerInvariant();
            if (ext == ".svg")
            {
                SvgSource svgSource = SvgSource.Load(IconPath, baseUri: null);
                IconSource = new SvgImage { Source = svgSource };
            }
            else
            {
                IconSource = new Bitmap(IconPath);
            }

            this.RaisePropertyChanged(nameof(HasCustomIcon));
        }
        catch (Exception ex)
        {
            IconLoadError = $"Failed to load: {ex.Message}";
            this.RaisePropertyChanged(nameof(HasCustomIcon));
        }
    }

    private ExternalToolContext BuildContextMenuPlacement()
    {
        ExternalToolContext result = ExternalToolContext.None;
        if (ContextOpenedFiles) result |= ExternalToolContext.OpenedFiles;
        if (ContextShelvedFiles) result |= ExternalToolContext.ShelvedFiles;
        if (ContextPendingChangelist) result |= ExternalToolContext.PendingChangelist;
        if (ContextDepotTree) result |= ExternalToolContext.DepotTree;
        if (ContextHistoryGrid) result |= ExternalToolContext.HistoryGrid;
        if (ContextSubmittedChange) result |= ExternalToolContext.SubmittedChange;
        return result;
    }

    /// <summary>
    /// Converts the item back to a persisted external tool definition.
    /// </summary>
    public ExternalToolDefinition ToDefinition()
    {
        return new ExternalToolDefinition
        {
            Id = _id,
            Name = Name,
            Description = Description,
            Application = Application,
            Arguments = Arguments,
            InitialDirectory = InitialDirectory,
            AddToToolsMenu = AddToToolsMenu,
            AddToContextMenu = AddToContextMenu,
            ContextMenuPlacement = BuildContextMenuPlacement(),
            RefreshAfterExecution = RefreshAfterExecution,
            RunInBackground = RunInBackground,
            PromptBeforeRun = PromptBeforeRun,
            CloseOnCompletion = CloseOnCompletion,
            IconPath = IconPath,
            IconKey = IconKey,
            SortOrder = SortOrder,
            IsEnabled = IsEnabled
        };
    }
}
