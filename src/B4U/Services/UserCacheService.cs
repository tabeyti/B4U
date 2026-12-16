using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using B4U.Perforce;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Provides centralized caching and access to Perforce user information
/// for autocomplete boxes and user lookups throughout the application.
/// </summary>
public class UserCacheService : IUserCacheService
{
    private readonly ILogger _logger;
    private readonly PerforceService _perforceService;
    private readonly object _lock = new();
    private List<string> _userNames = [];
    private bool _isLoaded;
    private Task? _loadingTask;

    public UserCacheService(ILogger logger, PerforceService perforceService)
    {
        _logger = logger;
        _perforceService = perforceService;
    }

    public IReadOnlyList<string> UserNames
    {
        get
        {
            lock (_lock)
            {
                return _userNames.ToList();
            }
        }
    }

    public bool IsLoaded
    {
        get
        {
            lock (_lock)
            {
                return _isLoaded;
            }
        }
    }

    public string? CurrentUser => _perforceService.User;

    public async Task EnsureLoadedAsync()
    {
        Task? existingTask;
        lock (_lock)
        {
            if (_isLoaded)
            {
                return;
            }

            if (_loadingTask != null)
            {
                existingTask = _loadingTask;
            }
            else
            {
                _loadingTask = LoadUsersInternalAsync();
                existingTask = _loadingTask;
            }
        }

        await existingTask.ConfigureAwait(false);
    }

    public async Task RefreshAsync()
    {
        lock (_lock)
        {
            _isLoaded = false;
            _loadingTask = null;
        }

        await EnsureLoadedAsync().ConfigureAwait(false);
    }

    public void Clear()
    {
        lock (_lock)
        {
            _userNames.Clear();
            _isLoaded = false;
            _loadingTask = null;
        }
    }

    private async Task LoadUsersInternalAsync()
    {
        try
        {
            var users = await _perforceService.UsersAsync().ConfigureAwait(false);
            var sortedNames = users
                .Select(u => u.User)
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(u => u, StringComparer.OrdinalIgnoreCase)
                .ToList();

            lock (_lock)
            {
                _userNames = sortedNames;
                _isLoaded = true;
                _loadingTask = null;
            }

            _logger.Debug("UserCacheService loaded {Count} users", sortedNames.Count);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to load users for cache");
            lock (_lock)
            {
                _loadingTask = null;
            }
        }
    }
}
