using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using Avalonia.Controls.Templates;
using DynamicData;
using B4U.Common;
using B4U.Controls;
using B4U.Configuration;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reactive.Linq;
using System.Threading.Tasks;
using ILogger = Serilog.ILogger;

namespace B4U.ViewModels.Tools;

public partial class UsersToolViewModel : ToolViewModelBase
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly INotificationService _notificationService;
    private readonly IToolNavigationService _toolNavigationService;

    private bool _hasLoaded;

    public ObservableCollection<UserRecord> AllUsers { get; } = [];
    public ObservableCollection<UserRecord> DisplayableUsers { get; } = [];

    public FlatTreeDataGridSource<UserRecord> UsersSource { get; }

    [Reactive] private UserRecord? _selectedUser;
    [Reactive] private string _textFilter = string.Empty;
    [Reactive] private int _currentPage = 1;
    [Reactive] private int _pageSize = UserSettings.DefaultPageSizeValue;
    [Reactive] private int _totalCount;
    [Reactive] private string _resultTotals = string.Empty;

    private readonly ConnectionManager _connectionManager;

    public UsersToolViewModel(
        ILogger logger,
        PerforceService perforceService,
        INotificationService notificationService,
        ConnectionManager connectionManager,
        UserSettings userSettings,
        IToolNavigationService toolNavigationService)
    {
        _logger = logger;
        _perforceService = perforceService;
        _notificationService = notificationService;
        _pageSize = userSettings.DefaultPageSize;
        _connectionManager = connectionManager;
        _toolNavigationService = toolNavigationService;

        IconKey = AppIconKeys.ToolUsers;
        Id = Title = "Users";

        UsersSource = new FlatTreeDataGridSource<UserRecord>(DisplayableUsers)
        {
            Columns =
            {
                new TemplateColumn<UserRecord>(
                    "User",
                    new FuncDataTemplate<UserRecord>((record, _) =>
                    {
                        if (record is null)
                        {
                            return null;
                        }

                        return new UserLinkControl
                        {
                            Username = record.User,
                            Email = record.Email,
                            AvatarSize = 22,
                            Spacing = 8,
                            FontSize = ThemeResourceResolver.ResolveDouble(AppVarKeys.FontSizeRegular, 12),
                            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                        };
                    }),
                    width: new GridLength(190),
                    options: new TemplateColumnOptions<UserRecord>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.User, y?.User),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.User, x?.User)
                    }),
                new TextColumn<UserRecord, string>(
                    "Full Name",
                    x => x.FullName,
                    width: new GridLength(2, GridUnitType.Star),
                    options: new TextColumnOptions<UserRecord>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.FullName, y?.FullName),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.FullName, x?.FullName)
                    }),
                new TextColumn<UserRecord, string>(
                    "Email",
                    x => x.Email,
                    width: new GridLength(2, GridUnitType.Star),
                    options: new TextColumnOptions<UserRecord>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Email, y?.Email),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Email, x?.Email)
                    }),
                new TextColumn<UserRecord, string>(
                    "Type",
                    x => x.Type,
                    width: new GridLength(110),
                    options: new TextColumnOptions<UserRecord>
                    {
                        CompareAscending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(x?.Type, y?.Type),
                        CompareDescending = (x, y) => StringComparer.OrdinalIgnoreCase.Compare(y?.Type, x?.Type)
                    }),
                new TextColumn<UserRecord, DateTime>(
                    "Last Access",
                    x => x.AccessDateTime,
                    width: new GridLength(180),
                    options: new TextColumnOptions<UserRecord>
                    {
                        CompareAscending = (x, y) => (x?.AccessDateTime ?? DateTime.MinValue).CompareTo(y?.AccessDateTime ?? DateTime.MinValue),
                        CompareDescending = (x, y) => (y?.AccessDateTime ?? DateTime.MinValue).CompareTo(x?.AccessDateTime ?? DateTime.MinValue)
                    }),
                new TextColumn<UserRecord, DateTime>(
                    "Last Update",
                    x => x.UpdateDateTime,
                    width: new GridLength(180),
                    options: new TextColumnOptions<UserRecord>
                    {
                        CompareAscending = (x, y) => (x?.UpdateDateTime ?? DateTime.MinValue).CompareTo(y?.UpdateDateTime ?? DateTime.MinValue),
                        CompareDescending = (x, y) => (y?.UpdateDateTime ?? DateTime.MinValue).CompareTo(x?.UpdateDateTime ?? DateTime.MinValue)
                    }),
            }
        };

        UsersSource.RowSelection!.SingleSelect = true;
        UsersSource.RowSelection.SelectionChanged += OnSelectionChanged;

        this.WhenAnyValue(vm => vm.TextFilter, vm => vm.PageSize)
            .Subscribe(_ =>
            {
                CurrentPage = 1;
                RefreshUsers();
            });

        this.WhenAnyValue(vm => vm.DisplayableUsers.Count, vm => vm.TotalCount,
                (displayable, total) => $"{displayable} / {total}")
            .BindTo(this, vm => vm.ResultTotals);

        this.WhenAnyValue(vm => vm.IsActive, vm => vm.IsSelected, (isActive, isSelected) => isActive || isSelected)
            .Where(isVisible => isVisible)
            .Subscribe(isVisible =>
            {
                if (_hasLoaded || _connectionManager.ActiveConnection is null)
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
        RefreshUsers();
    }

    [ReactiveCommand]
    private async Task Refresh()
    {
        try
        {
            IsLoading = true;
            IReadOnlyList<UserRecord> users = await _perforceService.UsersAsync();

            AllUsers.Clear();
            AllUsers.AddRange(users);
            CurrentPage = 1;
            RefreshUsers();
            _hasLoaded = true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load p4 users");
            await _notificationService.NotifyError(ex, "Failed to load users");
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task ShowForUserAsync(string user)
    {
        string filterValue = user?.Trim() ?? string.Empty;
        TextFilter = filterValue;
        CurrentPage = 1;

        if (!_hasLoaded)
        {
            await Refresh();
            return;
        }

        RefreshUsers();
    }

    [ReactiveCommand]
    private async Task ShowInHistory(UserRecord? user)
    {
        UserRecord? targetUser = user ?? SelectedUser;
        if (targetUser == null)
        {
            await _notificationService.NotifyWarning("Select a user first.", "Show In: History");
            return;
        }

        await _toolNavigationService.ShowUserInHistoryAsync(targetUser.User);
    }

    [ReactiveCommand]
    private async Task ShowInWorkspaces(UserRecord? user)
    {
        UserRecord? targetUser = user ?? SelectedUser;
        if (targetUser == null)
        {
            await _notificationService.NotifyWarning("Select a user first.", "Show In: Workspaces");
            return;
        }

        await _toolNavigationService.ShowUserInWorkspacesAsync(targetUser.User);
    }

    private void RefreshUsers() 
    {
        List<UserRecord> filteredUsers = new();

        foreach (UserRecord user in AllUsers)
        {
            if (!PassesTextFilter(user))
            {
                continue;
            }

            filteredUsers.Add(user);
        }

        TotalCount = filteredUsers.Count;

        DisplayableUsers.Clear();
        List<UserRecord> pagedUsers = filteredUsers
            .Skip((CurrentPage - 1) * PageSize)
            .Take(PageSize)
            .ToList();

        DisplayableUsers.AddRange(pagedUsers);
    }

    private bool PassesTextFilter(UserRecord user)
    {
        if (string.IsNullOrWhiteSpace(TextFilter))
        {
            return true;
        }

        return user.User.Contains(TextFilter, StringComparison.OrdinalIgnoreCase)
               || user.FullName.Contains(TextFilter, StringComparison.OrdinalIgnoreCase)
               || user.Email.Contains(TextFilter, StringComparison.OrdinalIgnoreCase)
               || user.Type.Contains(TextFilter, StringComparison.OrdinalIgnoreCase);
    }

    private void OnSelectionChanged(object? sender, TreeSelectionModelSelectionChangedEventArgs<UserRecord> args)
    {
        SelectedUser = UsersSource.RowSelection?.SelectedItem;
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
        AllUsers.Clear();
        DisplayableUsers.Clear();
        SelectedUser = null;
        CurrentPage = 1;
        TotalCount = 0;
    }
}
