using Avalonia.Threading;
using B4U.Configuration;
using B4U.Perforce;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs;
using B4U.Views.Dialogs;
using Serilog;
using System;
using System.Threading.Tasks;
using Ursa.Controls;

namespace B4U.Services
{
    /// <summary>
    /// Manages Perforce authentication flow when passwords expire or are invalid.
    /// Coordinates between PerforceService callbacks and the UI dialog system.
    /// </summary>
    public class PerforceAuthenticationService
    {
        private readonly IDialogService _dialogService;
        private readonly ConnectionManager _connectionManager;
        private readonly Serilog.ILogger _logger;
        private readonly INotificationService _notificationService;
        private readonly AppSettings _appSettings;
        private readonly UserSettings _userSettings;
        private readonly object _authSync = new();
        private Task<bool>? _authenticationTask;
        private string? _authenticationConnectionKey;
        private bool _isAuthenticating = false;
        private PerforceService? _perforceService; // Stored reference for LoginAsync

        public PerforceAuthenticationService(
            IDialogService dialogService,
            ConnectionManager connectionManager,
            ILogger logger,
            INotificationService notificationService,
            AppSettings appSettings,
            UserSettings userSettings)
        {
            _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
            _connectionManager = connectionManager ?? throw new ArgumentNullException(nameof(connectionManager));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
            _appSettings = appSettings ?? throw new ArgumentNullException(nameof(appSettings));
            _userSettings = userSettings ?? throw new ArgumentNullException(nameof(userSettings));
        }

        /// <summary>
        /// Initialize the authentication service by setting up the callback with PerforceService.
        /// </summary>
        /// <param name="perforceService">The PerforceService to attach the callback to</param>
        public void Initialize(PerforceService perforceService)
        {
            if (perforceService == null)
                throw new ArgumentNullException(nameof(perforceService));

            _perforceService = perforceService; // Store reference
            perforceService.LoginRequestCallback = LoginUserAsync;
            _logger.Information("PerforceAuthenticationService initialized with password callback");
        }

        /// <summary>
        /// Request password from user via dialog. This is the callback invoked by PerforceService.
        /// </summary>
        /// <param name="user">The Perforce username</param>
        /// <param name="client">The Perforce client workspace</param>
        /// <returns>True if login was successful, false otherwise</returns>
        private Task<bool> LoginUserAsync(string port, string user, string client)
        {
            string requestedKey = BuildConnectionKey(port, user, client);
            lock (_authSync)
            {
                if (_authenticationTask is { IsCompleted: false } authenticationTask)
                {
                    if (string.Equals(_authenticationConnectionKey, requestedKey, StringComparison.OrdinalIgnoreCase))
                    {
                        _logger.Debug("Authentication already in progress, joining existing prompt");
                        return authenticationTask;
                    }

                    _logger.Warning(
                        "Authentication already in progress for {ActiveConnection}; rejecting stale request for {RequestedConnection}",
                        _authenticationConnectionKey,
                        requestedKey);
                    return Task.FromResult(false);
                }

                _authenticationConnectionKey = requestedKey;
                _authenticationTask = LoginUserCoreAsync(port, user, client);
                return _authenticationTask;
            }
        }

        private async Task<bool> LoginUserCoreAsync(string port, string user, string client)
        {
            try
            {
                lock (_authSync)
                {
                    _isAuthenticating = true;
                }

                _logger.Information("Requesting password authentication for user: {User}, client: {Client}", user, client);

                var perforceService = _perforceService;
                if (perforceService == null)
                {
                    _logger.Error("PerforceAuthenticationService is not initialized with PerforceService.");
                    return false;
                }

                if (!IsCurrentConnection(perforceService, port, user, client))
                {
                    _logger.Warning(
                        "Ignoring authentication request for stale connection {User}@{Port} ({Client}); current connection is {CurrentUser}@{CurrentPort} ({CurrentClient})",
                        user,
                        port,
                        client,
                        perforceService.User,
                        perforceService.Port,
                        perforceService.Client);
                    return false;
                }

                var viewModel = new PasswordDialogViewModel(_logger, _notificationService)
                {
                    Username = user,
                    Client = client,
                    Port = port,
                    Message = "Your Perforce password has expired or is invalid. Please re-authenticate to continue."
                };

                var options = new OverlayDialogOptions
                {
                    Title = "Authentication Required",
                    HorizontalAnchor = HorizontalPosition.Center,
                    VerticalAnchor = VerticalPosition.Center,
                    CanLightDismiss = false,
                    CanDragMove = true,
                    IsCloseButtonVisible = true
                };

                await _dialogService.ShowOverlayModalAsync<PasswordDialogView, PasswordDialogViewModel>(
                    viewModel, "LocalHost", options);

                if (viewModel.DialogResult == true && !string.IsNullOrEmpty(viewModel.Password))
                {
                    _logger.Information("User provided password, attempting p4 login (SavePassword: {SavePassword})", 
                        viewModel.SavePassword);

                    // Use proper p4 login to create ticket instead of passing password with every command
                    bool loginSuccess = await perforceService.LoginAsync(viewModel.Password);
                    if (loginSuccess)
                    {
                        string? hostUnlockedTicket = await perforceService.GetHostUnlockedLoginTicketAsync(viewModel.Password).ConfigureAwait(false);
                        if (!string.IsNullOrWhiteSpace(hostUnlockedTicket))
                        {
                            _appSettings.SwarmSettings ??= new SwarmSettings();
                            _appSettings.SwarmSettings.Username ??= user;
                            _appSettings.SwarmSettings.Ticket = hostUnlockedTicket.Trim();
                            _userSettings.SwarmSettings ??= new SwarmSettings();
                            _userSettings.SwarmSettings.Username = _appSettings.SwarmSettings.Username;
                            _userSettings.SwarmSettings.Ticket = hostUnlockedTicket.Trim();
                            _userSettings.Save();
                            _logger.Information("Updated in-memory Swarm ticket override using a host-unlocked login ticket for user {User}", user);
                        }
                        else
                        {
                            _logger.Warning("Perforce login succeeded but no host-unlocked Swarm ticket could be generated for user {User}", user);
                        }

                        _logger.Information("p4 login successful, clearing password (will use ticket)");
                        
                        // Clear password from memory - P4 will use ticket automatically
                        _connectionManager.ClearActiveConnectionPassword();

                        // Return empty string to signal success (not the password)
                        return true;
                    }
                    else
                    {
                        _logger.Warning("p4 login failed, will retry authentication");
                        await Dispatcher.UIThread.InvokeAsync(async () =>
                            await _notificationService.NotifyError("Login failed. Please check your password.", "Authentication Error"));
                        return false;
                    }
                }
                else
                {
                    _logger.Information("User cancelled password authentication");
                    await Dispatcher.UIThread.InvokeAsync(async () =>
                        await _notificationService.NotifyWarning("Authentication cancelled. Some operations may not be available."));

                    return false;
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error during password authentication request");
                await Dispatcher.UIThread.InvokeAsync(async () =>
                    await _notificationService.NotifyError(ex, "Failed to show authentication dialog"));
                return false;
            }
            finally
            {
                lock (_authSync)
                {
                    _isAuthenticating = false;
                    _authenticationConnectionKey = null;
                }
            }
        }

        /// <summary>
        /// Gets whether an authentication dialog is currently being shown.
        /// </summary>
        public bool IsAuthenticationInProgress
        {
            get
            {
                lock (_authSync)
                {
                    return _isAuthenticating;
                }
            }
        }

        private static bool IsCurrentConnection(PerforceService perforceService, string port, string user, string client) =>
            string.Equals(perforceService.Port, port, StringComparison.OrdinalIgnoreCase)
            && string.Equals(perforceService.User, user, StringComparison.OrdinalIgnoreCase)
            && string.Equals(perforceService.Client, client, StringComparison.OrdinalIgnoreCase);

        private static string BuildConnectionKey(string port, string user, string client) =>
            $"{port}|{user}|{client}";
    }
}
