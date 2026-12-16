using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using AvaloniaEdit.Rendering;
using DynamicData;
using B4U.Common;
using B4U.Configuration;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.State;
using B4U.ViewModels.Dialogs;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using ILogger = Serilog.ILogger;

namespace B4U.ViewModels.Tools;

public partial class WorkspacesToolViewModel : ToolViewModelBase
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly INotificationService _notificationService;
    private readonly IDialogService _dialogService;
    private readonly AppState _appState;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private bool _hasLoaded;
    private bool _hasLoadedUsers;

    public ObservableCollection<WorkspaceRecord> AllWorkspaces { get; } = [];
    public ObservableCollection<WorkspaceRecord> DisplayableWorkspaces { get; } = [];
    public ObservableCollection<string> UserSuggestions { get; } = [];
    public FlatTreeDataGridSource<WorkspaceRecord> WorkspacesSource { get; }

    [Reactive] private WorkspaceRecord? _selectedWorkspace;
    [Reactive] private string _userFilter = string.Empty;
    [Reactive] private int _currentPage = 1;
    [Reactive] private int _pageSize = UserSettings.DefaultPageSizeValue;
    [Reactive] private int _totalCount;
    [Reactive] private string _resultTotals = string.Empty;

    private readonly ConnectionManager _connectionManager;

    /// <summary>
    /// Event raised when workspace switch is requested. Session coordination subscribes to trigger dependent refreshes.
    /// </summary>
    public event Func<string, Task>? WorkspaceSwitchRequested;

    public WorkspacesToolViewModel(
        ILogger logger,
        PerforceService perforceService,
        INotificationService notificationService,
        IDialogService dialogService,
        ConnectionManager connectionManager,
        AppState appState,
        UserSettings userSettings)
    {
        _logger = logger;
        _perforceService = perforceService;
        _notificationService = notificationService;
        _dialogService = dialogService;
        _appState = appState;
        _pageSize = userSettings.DefaultPageSize;
        _connectionManager = connectionManager;

        IconKey = AppIconKeys.ToolWorkspaces;
        Id = Title = "Workspaces";

        WorkspacesSource = new FlatTreeDataGridSource<WorkspaceRecord>(DisplayableWorkspaces)
        {
            Columns =
            {
                new TemplateColumn<WorkspaceRecord>(
                    string.Empty,
                    new FuncDataTemplate<WorkspaceRecord>((record, _) =>
                    {
                        if (record?.IsCurrentWorkspace != true) return null;
                        var icon = new Optris.Icons.Avalonia.Icon
                        {
                            Value = ThemeResourceResolver.ResolveIcon(AppIconKeys.StatusApproved),
                            Foreground = ThemeResourceResolver.ResolveBrush("AppBrush.Success", new SolidColorBrush(Color.FromRgb(0x4A, 0x90, 0xE2), 0.85)),
                            FontSize = ThemeResourceResolver.ResolveDouble(AppVarKeys.FontSizeH6, 14)
                        };
                        icon.Classes.Add("Success");
                        return icon;
                    }),
                    width: new GridLength(32)),
                new TextColumn<WorkspaceRecord, string>("Workspace", x => x.Client, width: new GridLength(220)),
                new TextColumn<WorkspaceRecord, string>("Owner", x => x.Owner, width: new GridLength(140)),
                new TextColumn<WorkspaceRecord, string>("Host", x => x.Host, width: new GridLength(180)),
                new TextColumn<WorkspaceRecord, string>("Root", x => x.Root, width: new GridLength(3, GridUnitType.Star)),
                new TextColumn<WorkspaceRecord, DateTime>("Last Access", x => x.AccessDateTime, width: new GridLength(180)),
                new TextColumn<WorkspaceRecord, DateTime>("Last Update", x => x.UpdateDateTime, width: new GridLength(180))
            }
        };

        WorkspacesSource.RowSelection!.SingleSelect = true;
        WorkspacesSource.RowSelection.SelectionChanged += OnSelectionChanged;

        this.WhenAnyValue(vm => vm.PageSize)
            .Subscribe(_ =>
            {
                CurrentPage = 1;
                RefreshLocal();
            });

        this.WhenAnyValue(vm => vm.UserFilter)
            .ThrottleOnScheduler(TimeSpan.FromMilliseconds(250), global::ReactiveUI.RxSchedulers.MainThreadScheduler)
            .DistinctUntilChanged()
            .Subscribe(async _ =>
            {
                if (!_hasLoaded)
                {
                    return;
                }

                CurrentPage = 1;
                await Refresh();
            });

        this.WhenAnyValue(vm => vm.DisplayableWorkspaces.Count, vm => vm.TotalCount,
                (displayable, total) => $"{displayable} / {total}")
            .BindTo(this, vm => vm.ResultTotals);

        this.WhenAnyValue(vm => vm.IsActive, vm => vm.IsSelected, (isActive, isSelected) => isActive || isSelected)
            .Where(isVisible => isVisible)
            .Subscribe(isVisible =>
            {
                if (_hasLoaded || IsLoading || _connectionManager.ActiveConnection is null)
                {
                    return;
                }

                _ = Refresh();
            });
    }

    [ReactiveCommand]
    private void LoadPage(int pageNumber)
    {
        CurrentPage = pageNumber;
        RefreshLocal();
    }

    [ReactiveCommand]
    private async Task Refresh()
    {
        await _refreshGate.WaitAsync();
        try
        {
            IsLoading = true;
            await EnsureUserSuggestionsLoadedAsync();

            string effectiveUser = string.IsNullOrWhiteSpace(UserFilter)
                ? _perforceService.User ?? string.Empty
                : UserFilter.Trim();

            IReadOnlyList<WorkspaceRecord> workspaces = await _perforceService.WorkspacesAsync(effectiveUser);

            string currentClient = _perforceService.Client ?? string.Empty;
            string currentServerId = _appState.UserInfo?.ServerId ?? string.Empty;

            foreach (WorkspaceRecord workspace in workspaces)
            {
                workspace.IsCurrentWorkspace = string.Equals(
                    workspace.Client, currentClient, StringComparison.OrdinalIgnoreCase);
            }

            AllWorkspaces.Clear();
            AllWorkspaces.AddRange(workspaces);
            CurrentPage = 1;
            RefreshLocal();
            _hasLoaded = true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load workspaces");
            await _notificationService.NotifyError(ex, "Failed to load workspaces");
        }
        finally
        {
            IsLoading = false;
            _refreshGate.Release();
        }
    }

    public async Task ShowForUserAsync(string user)
    {
        UserFilter = user;
        await Refresh();
    }

    [ReactiveCommand]
    private async Task CreateWorkspace()
    {
        string defaultOwner = _perforceService.User ?? string.Empty;
        string defaultHost = Environment.MachineName;

        WorkspaceEditorDialogResult? dialogResult = await _dialogService.ShowCreateWorkspaceDialogAsync(defaultOwner, defaultHost);
        if (dialogResult?.IsConfirmed != true)
        {
            return;
        }

        WorkspaceSaveResult saveResult = await _perforceService.SaveWorkspaceSpecAsync(dialogResult.WorkspaceSpec);
        if (!saveResult.Success)
        {
            await _notificationService.NotifyError(saveResult.Message, "Create Workspace");
            return;
        }

        await _notificationService.NotifySuccess(saveResult.Message, "Create Workspace");
        await Refresh();
    }

    [ReactiveCommand]
    private async Task OpenWorkspaceDetails(WorkspaceRecord? workspace)
    {
        WorkspaceRecord? targetWorkspace = workspace ?? SelectedWorkspace;
        if (targetWorkspace == null)
        {
            await _notificationService.NotifyWarning("Select a workspace first.", "Workspace");
            return;
        }

        await ShowWorkspaceDetailsAsync(targetWorkspace.Client, readOnly: false);
    }

    public async Task ShowWorkspaceDetailsAsync(string workspaceName, bool readOnly)
    {
        if (string.IsNullOrWhiteSpace(workspaceName))
        {
            await _notificationService.NotifyWarning("No workspace specified.", "Workspace");
            return;
        }

        WorkspaceSpecRecord? spec = await _perforceService.GetWorkspaceSpecAsync(workspaceName);
        if (spec == null)
        {
            await _notificationService.NotifyError($"Failed to load workspace spec for '{workspaceName}'.", "Workspace");
            return;
        }

        bool editRequested = await _dialogService.ShowWorkspaceDetailsDialogAsync(spec);
        if (readOnly || !editRequested)
        {
            return;
        }

        WorkspaceEditorDialogResult? editResult = await _dialogService.ShowEditWorkspaceDialogAsync(spec);
        if (editResult?.IsConfirmed != true)
        {
            return;
        }

        WorkspaceSaveResult saveResult = await _perforceService.SaveWorkspaceSpecAsync(editResult.WorkspaceSpec);
        if (!saveResult.Success)
        {
            await _notificationService.NotifyError(saveResult.Message, "Edit Workspace");
            return;
        }

        await _notificationService.NotifySuccess(saveResult.Message, "Edit Workspace");
        await Refresh();
    }

    private void RefreshLocal()
    {
        TotalCount = AllWorkspaces.Count;

        DisplayableWorkspaces.Clear();
        List<WorkspaceRecord> paged = AllWorkspaces
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();
        DisplayableWorkspaces.AddRange(paged);
    }

    private async Task EnsureUserSuggestionsLoadedAsync()
    {
        if (_hasLoadedUsers)
        {
            return;
        }

        IReadOnlyList<UserRecord> users = await _perforceService.UsersAsync();
        UserSuggestions.Clear();
        foreach (string user in users.Select(u => u.User).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(u => u))
        {
            UserSuggestions.Add(user);
        }

        _hasLoadedUsers = true;
    }

    private void OnSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<WorkspaceRecord> args)
    {
        SelectedWorkspace = WorkspacesSource.RowSelection?.SelectedItem;
    }

    public async Task OnConnectionChangedAsync(bool reloadIfVisible = true)
    {
        ResetForConnectionChange();
        if (reloadIfVisible && (IsActive || IsSelected))
        {
            await Refresh();
        }
    }

    public void ResetForConnectionChange()
    {
        _hasLoaded = false;
        _hasLoadedUsers = false;
        AllWorkspaces.Clear();
        DisplayableWorkspaces.Clear();
        UserSuggestions.Clear();
        SelectedWorkspace = null;
        CurrentPage = 1;
        TotalCount = 0;
    }

    /// <summary>
    /// Determines if the selected workspace can be switched to.
    /// A workspace can be switched to if it's on the same server (by ServerId) as the current connection.
    /// </summary>
    public bool CanSwitchToWorkspace(WorkspaceRecord? workspace)
    {
        if (workspace == null || workspace.IsCurrentWorkspace)
        {
            return false;
        }

        string currentServerId = _appState.UserInfo?.ServerId ?? string.Empty;
        if (string.IsNullOrEmpty(currentServerId))
        {
            return true;
        }

        if (string.IsNullOrEmpty(workspace.ServerId))
        {
            return true;
        }

        return string.Equals(workspace.ServerId, currentServerId, StringComparison.OrdinalIgnoreCase);
    }

    [ReactiveCommand]
    private async Task SwitchToWorkspace(WorkspaceRecord? workspace)
    {
        WorkspaceRecord? targetWorkspace = workspace ?? SelectedWorkspace;
        if (targetWorkspace == null)
        {
            await _notificationService.NotifyWarning("Select a workspace first.", "Switch Workspace");
            return;
        }

        if (targetWorkspace.IsCurrentWorkspace)
        {
            await _notificationService.NotifyInfo("This is already the active workspace.", "Switch Workspace");
            return;
        }

        if (!CanSwitchToWorkspace(targetWorkspace))
        {
            await _notificationService.NotifyWarning(
                $"Cannot switch to workspace '{targetWorkspace.Client}'. It belongs to a different server.",
                "Switch Workspace");
            return;
        }

        string? previousWorkspace = _connectionManager.ActiveConnection?.Client;
        try
        {
            IsLoading = true;

            bool switched = await _connectionManager.SwitchWorkspaceAsync(targetWorkspace.Client);
            if (!switched)
            {
                await _notificationService.NotifyError($"Failed to switch to workspace: {targetWorkspace.Client}", "Switch Workspace");
                return;
            }

            if (WorkspaceSwitchRequested != null)
            {
                await WorkspaceSwitchRequested.Invoke(targetWorkspace.Client);
            }

            UpdateCurrentWorkspaceMarkers(targetWorkspace.Client);
            RefreshLocal();

            _logger.Information("Switched to workspace: {Workspace}", targetWorkspace.Client);
            await _notificationService.NotifySuccess($"Switched to workspace: {targetWorkspace.Client}", "Switch Workspace");
        }
        catch (OperationCanceledException)
        {
            await RestorePreviousWorkspaceAsync(previousWorkspace);
            UpdateCurrentWorkspaceMarkers(previousWorkspace ?? _perforceService.Client ?? string.Empty);
            RefreshLocal();
            _logger.Information("Workspace switch to {Workspace} was cancelled", targetWorkspace.Client);
            await _notificationService.NotifyInfo("Workspace switch cancelled.", "Switch Workspace");
        }
        catch (Exception ex)
        {
            await RestorePreviousWorkspaceAsync(previousWorkspace);
            UpdateCurrentWorkspaceMarkers(previousWorkspace ?? _perforceService.Client ?? string.Empty);
            RefreshLocal();
            _logger.Error(ex, "Failed to switch to workspace {Workspace}", targetWorkspace.Client);
            await _notificationService.NotifyError(ex, "Failed to switch workspace");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task RestorePreviousWorkspaceAsync(string? previousWorkspace)
    {
        if (string.IsNullOrWhiteSpace(previousWorkspace)
            || string.Equals(_connectionManager.ActiveConnection?.Client, previousWorkspace, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        try
        {
            await _connectionManager.SwitchWorkspaceAsync(previousWorkspace);
        }
        catch (Exception rollbackEx)
        {
            _logger.Warning(
                rollbackEx,
                "Failed to restore workspace {Workspace} after unsuccessful switch",
                previousWorkspace);
        }
    }

    private void UpdateCurrentWorkspaceMarkers(string currentWorkspace)
    {
        foreach (WorkspaceRecord workspace in AllWorkspaces)
        {
            workspace.IsCurrentWorkspace = string.Equals(
                workspace.Client,
                currentWorkspace,
                StringComparison.OrdinalIgnoreCase);
        }
    }
}
