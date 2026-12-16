using B4U.Configuration;
using B4U.Perforce;
using B4U.Services;
using B4U.State;
using B4U.ViewModels;
using Serilog;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class StartupFunctionalTests
{
    private const string EnvironmentPrefix = "B4U_STARTUP_TEST";

    [Fact]
    public async Task InitializeAsync_WithNoSavedConnections_LeavesNoActiveConnectionAndClearsPerforceService()
    {
        UserSettings settings = CreateTempSettings(out string settingsPath);
        try
        {
            var appState = new AppState();
            var perforceService = new PerforceService(new LoggerConfiguration().CreateLogger())
            {
                Port = "stale:1666",
                User = "stale-user",
                Client = "stale-client",
                Password = "stale-password"
            };
            using var manager = new ConnectionManager(
                new LoggerConfiguration().CreateLogger(),
                appState,
                perforceService,
                settings);

            await manager.InitializeAsync();

            Assert.Null(manager.ActiveConnection);
            Assert.Null(perforceService.Port);
            Assert.Null(perforceService.User);
            Assert.Null(perforceService.Client);
            Assert.Null(perforceService.Password);
        }
        finally
        {
            DeleteTempSettings(settingsPath);
        }
    }

    [Fact]
    public async Task InitializeAsync_WithValidSavedConnection_RestoresConnectionAndUserInfo()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService admin = await environment!.CreateAdminServiceAsync();
        UserSettings settings = CreateTempSettings(out string settingsPath);
        try
        {
            ConnectionInfo saved = CreateConnection(environment, "Valid startup", environment.AdminUser, environment.AdminClient);
            settings.Connections.Add(saved);
            settings.ActiveConnectionKey = GetConnectionKey(saved);

            var appState = new AppState();
            var perforceService = new PerforceService(new LoggerConfiguration().CreateLogger());
            using var manager = new ConnectionManager(
                new LoggerConfiguration().CreateLogger(),
                appState,
                perforceService,
                settings);

            await manager.InitializeAsync();

            Assert.NotNull(manager.ActiveConnection);
            Assert.Equal(saved.Name, manager.ActiveConnection!.Name);
            Assert.True(manager.ActiveConnection.IsActive);
            Assert.Equal(environment.Port, perforceService.Port);
            Assert.Equal(environment.AdminUser, perforceService.User);
            Assert.Equal(environment.AdminClient, perforceService.Client);
            Assert.Equal("/", appState.CurrentDepotPath);
            await WaitForUserInfoAsync(appState, environment.AdminUser);
            Assert.Equal(environment.AdminUser, appState.UserInfo.UserName);
        }
        finally
        {
            DeleteTempSettings(settingsPath);
            _ = admin;
        }
    }

    [Fact]
    public async Task InitializeAsync_WithStalePreferredConnection_FallsBackToFirstValidConnection()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService admin = await environment!.CreateAdminServiceAsync();
        UserSettings settings = CreateTempSettings(out string settingsPath);
        try
        {
            ConnectionInfo valid = CreateConnection(environment, "Valid fallback", environment.AdminUser, environment.AdminClient);
            ConnectionInfo stale = new("Stale preferred", environment.Port, "missing-startup-user", environment.AdminClient, "bad-password");
            settings.Connections.Add(valid);
            settings.Connections.Add(stale);
            settings.ActiveConnectionKey = GetConnectionKey(stale);

            var appState = new AppState();
            var perforceService = new PerforceService(new LoggerConfiguration().CreateLogger());
            using var manager = new ConnectionManager(
                new LoggerConfiguration().CreateLogger(),
                appState,
                perforceService,
                settings);

            await manager.InitializeAsync();

            Assert.NotNull(manager.ActiveConnection);
            Assert.Equal(valid.Name, manager.ActiveConnection!.Name);
            Assert.True(manager.ActiveConnection.IsActive);
            Assert.DoesNotContain(manager.AvailableConnections, connection =>
                string.Equals(connection.Name, stale.Name, StringComparison.Ordinal)
                && connection.IsActive);
            Assert.Equal(environment.AdminUser, perforceService.User);
            Assert.Equal(environment.AdminClient, perforceService.Client);
            Assert.Equal(GetConnectionKey(valid), settings.ActiveConnectionKey);
        }
        finally
        {
            DeleteTempSettings(settingsPath);
            _ = admin;
        }
    }

    [Fact]
    public async Task InitializeAsync_WithOnlyStaleConnection_DoesNotActivateIt()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        UserSettings settings = CreateTempSettings(out string settingsPath);
        try
        {
            ConnectionInfo stale = new("Only stale", environment!.Port, "missing-startup-user", environment.AdminClient, "bad-password");
            settings.Connections.Add(stale);
            settings.ActiveConnectionKey = GetConnectionKey(stale);

            var appState = new AppState();
            var perforceService = new PerforceService(new LoggerConfiguration().CreateLogger());
            using var manager = new ConnectionManager(
                new LoggerConfiguration().CreateLogger(),
                appState,
                perforceService,
                settings);

            await manager.InitializeAsync();

            Assert.Null(manager.ActiveConnection);
            Assert.False(stale.IsActive);
            Assert.Null(perforceService.Port);
            Assert.Null(perforceService.User);
            Assert.Null(perforceService.Client);
            Assert.Null(perforceService.Password);
        }
        finally
        {
            DeleteTempSettings(settingsPath);
        }
    }

    private static ConnectionInfo CreateConnection(
        FunctionalTestEnvironment environment,
        string name,
        string user,
        string client) =>
        new(name, environment.Port, user, client, environment.Password);

    private static UserSettings CreateTempSettings(out string settingsPath)
    {
        settingsPath = Path.Combine(Path.GetTempPath(), $"b4u-startup-functional-{Guid.NewGuid():N}.json");
        return new UserSettings(settingsPath);
    }

    private static void DeleteTempSettings(string settingsPath)
    {
        if (File.Exists(settingsPath))
        {
            File.Delete(settingsPath);
        }
    }

    private static async Task WaitForUserInfoAsync(AppState appState, string expectedUser)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(5);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (string.Equals(appState.UserInfo.UserName, expectedUser, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    private static string GetConnectionKey(ConnectionInfo connection) =>
        $"{connection.Port}|{connection.User}|{connection.Client}";
}
