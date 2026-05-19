using B4U.Perforce;
using B4U.Perforce.Native;
using B4U.Perforce.Records;
using B4U.Configuration;
using B4U.State;
using B4U.ViewModels;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reactive.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace B4U.Services;

/// <summary>
/// Manages multiple Perforce connections and handles connection switching.
/// Integrates with AppState for reactive updates across the application.
/// </summary>
public partial class ConnectionManager : ReactiveObject, IDisposable
{
    private readonly ILogger _logger;
    private readonly AppState _appState;
    private readonly PerforceConnectionPool _connectionPool;
    private readonly PerforceService _perforceService;
    private readonly UserSettings _userSettings;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [Reactive] private ConnectionInfo? _activeConnection;

    public ObservableCollection<ConnectionInfo> AvailableConnections { get; } = [];

    public ConnectionManager(ILogger logger, AppState appState, PerforceService perforceService, UserSettings userSettings)
    {
        _logger = logger;
        _appState = appState;
        _connectionPool = new PerforceConnectionPool(logger, perforceService.NativeLoggingOptions);
        _perforceService = perforceService;
        _userSettings = userSettings;

        // React to connection changes and update user info
        this.WhenAnyValue(x => x.ActiveConnection)
            .Where(conn => conn != null)
            .Subscribe(async conn => await UpdateUserInfoAsync(conn!));
    }

    /// <summary>
    /// Loads persisted connections and restores the active connection when possible.
    /// </summary>
    public async Task InitializeAsync()
    {
        AvailableConnections.Clear();

        foreach (ConnectionInfo persistedConnection in _userSettings.Connections)
        {
            AvailableConnections.Add(new ConnectionInfo(
                persistedConnection.Name,
                persistedConnection.Port,
                persistedConnection.User,
                persistedConnection.Client,
                persistedConnection.Password));
        }

        if (AvailableConnections.Count == 0)
        {
            ActiveConnection = null;
            _perforceService.Port = null;
            _perforceService.User = null;
            _perforceService.Client = null;
            _perforceService.Password = null;
            UpdateActiveConnectionFlags();
            return;
        }

        ConnectionInfo? preferred = AvailableConnections.FirstOrDefault(connection =>
            string.Equals(GetConnectionKey(connection), _userSettings.ActiveConnectionKey, StringComparison.OrdinalIgnoreCase));

        ConnectionInfo target = preferred ?? AvailableConnections[0];
        bool switched = await SwitchToConnectionAsync(target);

        if (!switched && !ReferenceEquals(target, AvailableConnections[0]))
        {
            await SwitchToConnectionAsync(AvailableConnections[0]);
        }
    }

    /// <summary>
    /// Add a new connection configuration
    /// </summary>
    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    public async Task<bool> AddConnectionAsync(string name, string port, string user, string client, string? password = null)
    {
        try
        {
            var connection = new ConnectionInfo(name, port, user, client, password);

            if (AvailableConnections.Any(existing =>
                    string.Equals(GetConnectionKey(existing), GetConnectionKey(connection), StringComparison.OrdinalIgnoreCase)))
            {
                _logger.Warning("Connection already exists: {Name} ({Port}/{User}/{Client})", name, port, user, client);
                return false;
            }

            // Test the connection before adding
            var testResult = await TestConnectionAsync(connection);
            if (!testResult.IsSuccess)
            {
                _logger.Warning("Failed to add connection {Name}: {Error}", name, testResult.ErrorMessage);
                return false;
            }

            AvailableConnections.Add(connection);
            _logger.Information("Added connection: {Name} ({Port})", name, port);
            SaveConnectionsToSettings();

            // If this is the first connection, make it active
            await _connectionLock.WaitAsync();
            try
            {
                if (ActiveConnection == null)
                {
                    await SwitchToConnectionAsync(connection);
                }
            }
            finally
            {
                _connectionLock.Release();
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error adding connection {Name}", name);
            return false;
        }
    }

    /// <summary>
    /// Switch to a different connection
    /// </summary>
    public async Task<bool> SwitchToConnectionAsync(ConnectionInfo connection)
    {
        try
        {
            if (!AvailableConnections.Contains(connection))
            {
                _logger.Warning("Attempted to switch to unknown connection: {Name}", connection.Name);
                return false;
            }

            var testResult = await TestConnectionAsync(connection);
            if (!testResult.IsSuccess && !IsAuthenticationFailure(testResult.ErrorMessage))
            {
                _logger.Warning("Connection test failed for {Name}: {Error}", connection.Name, testResult.ErrorMessage);
                return false;
            }

            if (!testResult.IsSuccess)
            {
                _logger.Information(
                    "Connection test for {Name} requires authentication; continuing to login preflight",
                    connection.Name);
            }

            string? previousPort = _perforceService.Port;
            string? previousUser = _perforceService.User;
            string? previousClient = _perforceService.Client;
            string? previousPassword = _perforceService.Password;

            // Configure PerforceService before the auth preflight so p4 login can target this connection.
            _perforceService.Port = connection.Port;
            _perforceService.User = connection.User;
            _perforceService.Client = connection.Client;
            _perforceService.Password = connection.Password;

            bool authenticated = await _perforceService.EnsureAuthenticatedAsync();
            if (!authenticated)
            {
                _perforceService.Port = previousPort;
                _perforceService.User = previousUser;
                _perforceService.Client = previousClient;
                _perforceService.Password = previousPassword;
                _logger.Warning("Connection authentication preflight failed for {Name}", connection.Name);
                return false;
            }

            ActiveConnection = connection;
            UpdateActiveConnectionFlags();
            _logger.Information("Switched to connection: {Name}", connection.Name);

            // Reset depot path to root when switching connections
            _appState.CurrentDepotPath = "/";
            SaveConnectionsToSettings();

            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error switching to connection {Name}", connection.Name);
            return false;
        }
    }

    /// <summary>
    /// Switch the active workspace/client for the current connection.
    /// Updates PerforceService, persisted connection state, and AppState user info.
    /// </summary>
    public async Task<bool> SwitchWorkspaceAsync(string workspaceName)
    {
        if (string.IsNullOrWhiteSpace(workspaceName))
        {
            _logger.Warning("Cannot switch workspace: workspace name is empty");
            return false;
        }

        if (ActiveConnection == null)
        {
            _logger.Warning("Cannot switch workspace: no active connection");
            return false;
        }

        try
        {
            if (string.Equals(ActiveConnection.Client, workspaceName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            _perforceService.Client = workspaceName;
            ActiveConnection.Client = workspaceName;

            UpdateActiveConnectionFlags();
            SaveConnectionsToSettings();

            await UpdateUserInfoAsync(ActiveConnection);

            _logger.Information("Switched active workspace to {Workspace}", workspaceName);
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to switch active workspace to {Workspace}", workspaceName);
            return false;
        }
    }

    /// <summary>
    /// Execute a Perforce command using the active connection
    /// </summary>
    public async Task<IReadOnlyList<JsonElement>> RunAsync(string cmd, params string[] args)
    {
        if (ActiveConnection == null)
            throw new InvalidOperationException("No active connection available");

        return await _connectionPool.RunAsync(
            ActiveConnection.Port,
            ActiveConnection.User,
            ActiveConnection.Client,
            ActiveConnection.Password,
            cmd,
            args);
    }

    /// <summary>
    /// Test if a connection is valid.
    /// </summary>
    public async Task<ConnectionTestResult> TestConnectionAsync(ConnectionInfo connection)
    {
        try
        {
            var result = await _connectionPool.RunAsync(
                connection.Port,
                connection.User,
                connection.Client,
                connection.Password,
                "info");

            return result.Any()
                ? ConnectionTestResult.Success()
                : ConnectionTestResult.Failure("No response from server");
        }
        catch (Exception ex)
        {
            return ConnectionTestResult.Failure(ex.Message);
        }
    }

    /// <summary>
    /// Update AppState with user info from the active connection
    /// </summary>
    private async Task UpdateUserInfoAsync(ConnectionInfo connection)
    {
        try
        {
            var infoResult = await RunAsync("info");
            if (infoResult.Any())
            {
                var infoRecord = JsonSerializer.Deserialize<InfoRecord>(infoResult.First().GetRawText(), JsonOptions);
                if (infoRecord != null)
                {
                    _appState.UserInfo = infoRecord;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to update user info for connection {Name}", connection.Name);
        }
    }

    /// <summary>
    /// Update the password for the active connection.
    /// This is typically called after successful re-authentication.
    /// </summary>
    /// <param name="password">The new password</param>
    public void UpdateActiveConnectionPassword(string password)
    {
        if (ActiveConnection == null)
        {
            _logger.Warning("Cannot update password: no active connection");
            return;
        }

        _logger.Information("Updating password for connection: {Name}", ActiveConnection.Name);

        // Update PerforceService immediately
        _perforceService.Password = password;

        
        ActiveConnection.Password = password;
        SaveConnectionsToSettings();

        _logger.Debug("Password updated successfully for connection: {Name}", ActiveConnection.Name);
    }

    /// <summary>
    /// Clear the password from the active connection after successful ticket-based login.
    /// This is the secure approach - let P4 tickets handle authentication.
    /// </summary>
    public void ClearActiveConnectionPassword()
    {
        ConnectionInfo? connection = AvailableConnections.FirstOrDefault(candidate =>
            string.Equals(candidate.Port, _perforceService.Port, StringComparison.OrdinalIgnoreCase)
            && string.Equals(candidate.User, _perforceService.User, StringComparison.OrdinalIgnoreCase)
            && string.Equals(candidate.Client, _perforceService.Client, StringComparison.OrdinalIgnoreCase))
            ?? ActiveConnection;

        if (connection == null)
        {
            _logger.Warning("Cannot clear password: no active or pending connection matches the Perforce service");
            _perforceService.Password = null;
            return;
        }

        _logger.Information("Clearing password for connection: {Name} (using tickets)", connection.Name);

        // Clear password from PerforceService - P4 will use ticket
        _perforceService.Password = null;

        // Clear from connection info
        connection.Password = null;
        SaveConnectionsToSettings();

        _logger.Debug("Password cleared successfully for connection: {Name}", connection.Name);
    }

    /// <summary>
    /// Update an existing connection with new values.
    /// </summary>
    public async Task<bool> UpdateConnectionAsync(ConnectionInfo existingConnection, string name, string port, string user, string client, string? password = null)
    {
        try
        {
            if (!AvailableConnections.Contains(existingConnection))
            {
                _logger.Warning("Attempted to update unknown connection");
                return false;
            }

            // Create a test connection with the new values
            var testConnection = new ConnectionInfo(name, port, user, client, password);
            var testResult = await TestConnectionAsync(testConnection);
            if (!testResult.IsSuccess)
            {
                _logger.Warning("Failed to update connection {Name}: {Error}", name, testResult.ErrorMessage);
                return false;
            }

            // Update the existing connection in place
            existingConnection.Name = name;
            existingConnection.Port = port;
            existingConnection.User = user;
            existingConnection.Client = client;
            existingConnection.Password = password;

            _logger.Information("Updated connection: {Name} ({Port})", name, port);
            SaveConnectionsToSettings();

            // If this is the active connection, update PerforceService
            if (ActiveConnection == existingConnection)
            {
                _perforceService.Port = port;
                _perforceService.User = user;
                _perforceService.Client = client;
                _perforceService.Password = password;
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error updating connection {Name}", name);
            return false;
        }
    }

    public void RemoveConnection(ConnectionInfo connection)
    {
        if (AvailableConnections.Remove(connection))
        {
            _logger.Information("Removed connection: {Name}", connection.Name);
            SaveConnectionsToSettings();

            // If this was the active connection, switch to another one or null
            if (ActiveConnection == connection)
            {
                var next = AvailableConnections.FirstOrDefault();
                if (next != null)
                {
                    _ = SwitchToConnectionAsync(next);
                }
                else
                {
                    ActiveConnection = null;
                    _perforceService.Port = null;
                    _perforceService.User = null;
                    _perforceService.Client = null;
                    _perforceService.Password = null;
                    UpdateActiveConnectionFlags();
                    SaveConnectionsToSettings();
                    // Notify listeners via ActiveConnection becoming null
                }
            }
        }
    }

    private static string GetConnectionKey(ConnectionInfo connection) =>
        $"{connection.Port}|{connection.User}|{connection.Client}";

    /// <summary>
    /// Tries to resolve the default P4V connection settings file path.
    /// </summary>
    public string? GetDefaultP4VConnectionsPath()
    {
        string userFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrWhiteSpace(userFolder))
        {
            return null;
        }

        string[] candidates =
        [
            Path.Combine(userFolder, ".p4qt", "ApplicationSettings.xml"),
            Path.Combine(userFolder, ".p4qt", "applicationSettings.xml"),
        ];

        return candidates.FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// Imports connections from a P4V settings XML file.
    /// </summary>
    public ConnectionImportResult ImportConnectionsFromP4V(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return ConnectionImportResult.Failed("File path is required.");
        }

        if (!File.Exists(filePath))
        {
            return ConnectionImportResult.Failed($"File not found: {filePath}");
        }

        var imported = new List<ConnectionInfo>();
        var importedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var warnings = new List<string>();

        try
        {
            XDocument document = XDocument.Load(filePath);

            IEnumerable<XElement> connectionSettings = document
                .Descendants("PropertyList")
                .Where(element => string.Equals(
                    (string?)element.Attribute("varName"),
                    "Connection",
                    StringComparison.OrdinalIgnoreCase));

            foreach (XElement connectionSetting in connectionSettings)
            {
                IEnumerable<string> openWorkspaceEntries = connectionSetting
                    .Elements("StringList")
                    .Where(element => string.Equals((string?)element.Attribute("varName"), "OpenWorkspaces", StringComparison.OrdinalIgnoreCase))
                    .Elements("String")
                    .Select(element => (element.Value ?? string.Empty).Trim())
                    .Where(value => !string.IsNullOrWhiteSpace(value));

                foreach (string entry in openWorkspaceEntries)
                {
                    if (!TryParseP4VConnectionTuple(entry, out string port, out string user, out string client))
                    {
                        warnings.Add($"Skipped unsupported OpenWorkspaces entry: {entry}");
                        continue;
                    }

                    AddImportedConnection(imported, importedKeys, port, user, client);
                }

                IEnumerable<string> recentConnectionEntries = connectionSetting
                    .Elements("StringList")
                    .Where(element => string.Equals((string?)element.Attribute("varName"), "RecentConnections", StringComparison.OrdinalIgnoreCase))
                    .Elements("String")
                    .Select(element => (element.Value ?? string.Empty).Trim())
                    .Where(value => !string.IsNullOrWhiteSpace(value));

                foreach (string entry in recentConnectionEntries)
                {
                    if (!TryParseP4VConnectionTuple(entry, out string port, out string user, out string client))
                    {
                        warnings.Add($"Skipped unsupported RecentConnections entry: {entry}");
                        continue;
                    }

                    AddImportedConnection(imported, importedKeys, port, user, client);
                }
            }

            if (imported.Count == 0)
            {
                IEnumerable<XElement> elements = document.Descendants();
                foreach (XElement element in elements)
                {
                    string? port = GetNamedValue(element, "port", "P4PORT");
                    string? user = GetNamedValue(element, "user", "P4USER");
                    string? client = GetNamedValue(element, "client", "workspace", "P4CLIENT");

                    if (string.IsNullOrWhiteSpace(port) || string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(client))
                    {
                        continue;
                    }

                    AddImportedConnection(imported, importedKeys, port, user, client);
                }
            }

            if (imported.Count == 0)
            {
                return ConnectionImportResult.Failed("No connections were found in the selected P4V settings file.");
            }

            int addedCount = 0;
            foreach (ConnectionInfo candidate in imported)
            {
                bool exists = AvailableConnections.Any(existing =>
                    string.Equals(GetConnectionKey(existing), GetConnectionKey(candidate), StringComparison.OrdinalIgnoreCase));

                if (exists)
                {
                    warnings.Add($"Skipped duplicate connection: {candidate.User}@{candidate.Port} ({candidate.Client})");
                    continue;
                }

                AvailableConnections.Add(candidate);
                addedCount++;
            }

            if (addedCount > 0)
            {
                SaveConnectionsToSettings();
            }

            return ConnectionImportResult.Succeeded(addedCount, warnings);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to import connections from P4V file: {FilePath}", filePath);
            return ConnectionImportResult.Failed($"Failed to parse file: {ex.Message}");
        }
    }

    private static void AddImportedConnection(
        List<ConnectionInfo> imported,
        HashSet<string> importedKeys,
        string port,
        string user,
        string client)
    {
        var candidate = new ConnectionInfo(
            $"{user}@{port} ({client})",
            port.Trim(),
            user.Trim(),
            client.Trim(),
            password: null);

        string key = GetConnectionKey(candidate);
        if (importedKeys.Contains(key))
        {
            return;
        }

        imported.Add(candidate);
        importedKeys.Add(key);
    }

    private static bool TryParseP4VConnectionTuple(
        string entry,
        out string port,
        out string user,
        out string client)
    {
        port = string.Empty;
        user = string.Empty;
        client = string.Empty;

        string[] parts = entry
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Trim())
            .ToArray();

        if (parts.Length < 3)
        {
            return false;
        }

        port = parts[0];
        user = parts[1];
        client = parts[2];
        return !string.IsNullOrWhiteSpace(port)
            && !string.IsNullOrWhiteSpace(user)
            && !string.IsNullOrWhiteSpace(client);
    }

    private static string? GetNamedValue(XElement element, params string[] keys)
    {
        foreach (string key in keys)
        {
            XAttribute? direct = element.Attribute(key);
            if (direct != null && !string.IsNullOrWhiteSpace(direct.Value))
            {
                return direct.Value;
            }

            XElement? directChild = element.Element(key);
            if (directChild != null && !string.IsNullOrWhiteSpace(directChild.Value))
            {
                return directChild.Value;
            }

            IEnumerable<XElement> namedChildren = element.Elements()
                .Where(child =>
                    string.Equals((string?)child.Attribute("name"), key, StringComparison.OrdinalIgnoreCase)
                    || string.Equals((string?)child.Attribute("key"), key, StringComparison.OrdinalIgnoreCase)
                    || string.Equals((string?)child.Attribute("varName"), key, StringComparison.OrdinalIgnoreCase));

            foreach (XElement child in namedChildren)
            {
                string? value = (string?)child.Attribute("value") ?? child.Value;
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }
        }

        return null;
    }

    private static bool IsAuthenticationFailure(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return false;
        }

        return message.Contains("your session has expired", StringComparison.OrdinalIgnoreCase)
            || (message.Contains("Perforce password", StringComparison.OrdinalIgnoreCase)
                && (message.Contains("invalid", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("unset", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("missing", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("not set", StringComparison.OrdinalIgnoreCase)))
            || ((message.Contains("P4PASSWD", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("P4PWD", StringComparison.OrdinalIgnoreCase))
                && (message.Contains("invalid", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("unset", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("missing", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("not set", StringComparison.OrdinalIgnoreCase)));
    }

    private void UpdateActiveConnectionFlags()
    {
        string? activeKey = ActiveConnection != null ? GetConnectionKey(ActiveConnection) : null;
        foreach (ConnectionInfo connection in AvailableConnections)
        {
            connection.IsActive = activeKey != null
                && string.Equals(GetConnectionKey(connection), activeKey, StringComparison.OrdinalIgnoreCase);
        }
    }

    private void SaveConnectionsToSettings()
    {
        try
        {
            _userSettings.Connections = [.. AvailableConnections.Select(connection =>
                new ConnectionInfo(connection.Name, connection.Port, connection.User, connection.Client, connection.Password))];
            _userSettings.ActiveConnectionKey = ActiveConnection != null ? GetConnectionKey(ActiveConnection) : null;
            _userSettings.Save();
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to persist connection settings");
        }
    }

    public void Dispose()
    {
        _connectionPool?.Dispose();
    }
}

/// <summary>
/// Result of connection testing
/// </summary>
public record ConnectionTestResult(bool IsSuccess, string? ErrorMessage = null)
{
    public static ConnectionTestResult Success() => new(true);
    public static ConnectionTestResult Failure(string error) => new(false, error);
}

/// <summary>
/// Result from importing connection settings.
/// </summary>
public record ConnectionImportResult(bool Success, int AddedCount, IReadOnlyList<string> Warnings, string? ErrorMessage = null)
{
    public static ConnectionImportResult Succeeded(int addedCount, IReadOnlyList<string> warnings) =>
        new(true, addedCount, warnings, null);

    public static ConnectionImportResult Failed(string errorMessage) =>
        new(false, 0, Array.Empty<string>(), errorMessage);
}
