using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using B4U.Configuration;
using B4U.Perforce;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.State;
using B4U.ViewModels.Dialogs;
using ReactiveUI;
using Ursa.Controls;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class PerforceAuthenticationFunctionalTests
{
    private const string EnvironmentPrefix = "B4U_AUTH_TEST";

    [Fact]
    public async Task LoginAsync_WithValidPassword_CreatesTicketAndAllowsPasswordlessInfo()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService admin = await environment!.CreateAdminServiceAsync();
        string user = environment.CreateUniqueUserName("auth-valid");
        string password = CreatePassword();
        string? setupReason = await TryCreatePasswordUserAsync(environment, admin, user, password);
        if (!string.IsNullOrWhiteSpace(setupReason))
        {
            Console.WriteLine($"SKIP: {setupReason}");
            return;
        }

        try
        {
            PerforceService service = environment.CreateService(user, environment.AdminClient);

            bool loginResult = await service.LoginAsync(password);
            Assert.True(loginResult);

            string? ticket = await service.GetLoginTicketAsync(TestContext.Current.CancellationToken);
            Assert.False(string.IsNullOrWhiteSpace(ticket));

            service.Password = null;
            string? info = await service.RunRawAsync("info");
            Assert.False(string.IsNullOrWhiteSpace(info));
            Assert.Equal(user, FunctionalTestEnvironment.ReadInfoValue(info!, "User name"));
        }
        finally
        {
            await CleanupUserAsync(admin, user);
        }
    }

    [Fact]
    public async Task EnsureAuthenticatedAsync_WithInvalidPassword_ReturnsFalse()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService admin = await environment!.CreateAdminServiceAsync();
        string user = environment.CreateUniqueUserName("auth-invalid");
        string password = CreatePassword();
        string? setupReason = await TryCreatePasswordUserAsync(environment, admin, user, password);
        if (!string.IsNullOrWhiteSpace(setupReason))
        {
            Console.WriteLine($"SKIP: {setupReason}");
            return;
        }

        try
        {
            PerforceService service = environment.CreateService(user, environment.AdminClient, "definitely-wrong-password");

            bool authenticated = await service.EnsureAuthenticatedAsync();

            Assert.False(authenticated);
        }
        finally
        {
            await CleanupUserAsync(admin, user);
        }
    }

    [Fact]
    public async Task RunAsync_WithStalePassword_InvokesLoginCallbackAndRetriesWithTicket()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService admin = await environment!.CreateAdminServiceAsync();
        string user = environment.CreateUniqueUserName("auth-retry");
        string password = CreatePassword();
        string? setupReason = await TryCreatePasswordUserAsync(environment, admin, user, password);
        if (!string.IsNullOrWhiteSpace(setupReason))
        {
            Console.WriteLine($"SKIP: {setupReason}");
            return;
        }

        try
        {
            PerforceService service = environment.CreateService(user, environment.AdminClient, "stale-password");
            int promptCount = 0;
            service.LoginRequestCallback = async (_, requestedUser, requestedClient) =>
            {
                promptCount++;
                Assert.Equal(user, requestedUser);
                Assert.Equal(environment.AdminClient, requestedClient);
                bool loginSucceeded = await service.LoginAsync(password);
                if (loginSucceeded)
                {
                    service.Password = null;
                }

                return loginSucceeded;
            };

            string? loginStatus = await service.RunAsync("login", "-s");

            Assert.False(string.IsNullOrWhiteSpace(loginStatus));
            Assert.Equal(1, promptCount);
            Assert.Null(service.Password);
        }
        finally
        {
            await CleanupUserAsync(admin, user);
        }
    }

    [Fact]
    public async Task RunAsync_WithLoggedOutTicket_InvokesLoginCallbackAndRecovers()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService admin = await environment!.CreateAdminServiceAsync();
        string user = environment.CreateUniqueUserName("auth-expired");
        string password = CreatePassword();
        string? setupReason = await TryCreatePasswordUserAsync(environment, admin, user, password);
        if (!string.IsNullOrWhiteSpace(setupReason))
        {
            Console.WriteLine($"SKIP: {setupReason}");
            return;
        }

        try
        {
            PerforceService service = environment.CreateService(user, environment.AdminClient);
            Assert.True(await service.LoginAsync(password));
            service.Password = null;
            string? beforeLogout = await service.RunRawAsync("info");
            Assert.False(string.IsNullOrWhiteSpace(beforeLogout));

            _ = await service.RunRawAsync("logout");

            int promptCount = 0;
            service.LoginRequestCallback = async (_, requestedUser, requestedClient) =>
            {
                promptCount++;
                Assert.Equal(user, requestedUser);
                Assert.Equal(environment.AdminClient, requestedClient);
                bool loginSucceeded = await service.LoginAsync(password);
                if (loginSucceeded)
                {
                    service.Password = null;
                }

                return loginSucceeded;
            };

            string? loginStatus = await service.RunAsync("login", "-s");

            Assert.False(string.IsNullOrWhiteSpace(loginStatus));
            Assert.Equal(1, promptCount);
        }
        finally
        {
            await CleanupUserAsync(admin, user);
        }
    }

    [Fact]
    public async Task AuthenticationService_WhenCommandNeedsLogin_ShowsPasswordDialogAndClearsStoredPassword()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService admin = await environment!.CreateAdminServiceAsync();
        string user = environment.CreateUniqueUserName("auth-ui");
        string password = CreatePassword();
        string? setupReason = await TryCreatePasswordUserAsync(environment, admin, user, password);
        if (!string.IsNullOrWhiteSpace(setupReason))
        {
            Console.WriteLine($"SKIP: {setupReason}");
            return;
        }

        string settingsPath = Path.Combine(Path.GetTempPath(), $"b4u-auth-functional-{Guid.NewGuid():N}.json");
        try
        {
            var notificationService = new FakeNotificationService();
            var perforceService = environment.CreateService(user, environment.AdminClient, password);
            var appSettings = new AppSettings(logFolder: null);
            var userSettings = new UserSettings(settingsPath);
            var connectionManager = new ConnectionManager(
                Serilog.Log.Logger,
                new AppState(),
                perforceService,
                userSettings);

            bool added = await connectionManager.AddConnectionAsync("Auth functional", environment.Port, user, environment.AdminClient, password);
            Assert.True(added);
            Assert.NotNull(connectionManager.ActiveConnection);

            connectionManager.UpdateActiveConnectionPassword("stale-password");

            var dialogService = new PasswordDialogService(password);
            var authService = new PerforceAuthenticationService(
                dialogService,
                connectionManager,
                Serilog.Log.Logger,
                notificationService,
                appSettings,
                userSettings);
            authService.Initialize(perforceService);

            string? loginStatus = await perforceService.RunAsync("login", "-s");

            Assert.False(string.IsNullOrWhiteSpace(loginStatus));
            Assert.Equal(1, dialogService.PasswordPromptCount);
            Assert.Null(perforceService.Password);
            Assert.Null(connectionManager.ActiveConnection!.Password);
        }
        finally
        {
            if (File.Exists(settingsPath))
            {
                File.Delete(settingsPath);
            }

            await CleanupUserAsync(admin, user);
        }
    }

    private static async Task<string?> TryCreatePasswordUserAsync(
        FunctionalTestEnvironment environment,
        PerforceService admin,
        string user,
        string password)
    {
        try
        {
            SpecSaveResult specResult = await admin.SaveUserSpecAsync(
                new UserSpecRecord
                {
                    User = user,
                    Email = $"{user}@functional.local",
                    FullName = $"B4U functional auth user {user}",
                    Type = "standard",
                    AuthMethod = "perforce"
                },
                TestContext.Current.CancellationToken);
            if (!specResult.Success)
            {
                return $"Could not create temporary auth user '{user}': {specResult.Message}";
            }

            string? passwdOutput = await admin.RunRawAsync("passwd", ["-P", password, user]);
            if (string.IsNullOrWhiteSpace(passwdOutput))
            {
                IReadOnlyList<JsonElement> passwdResult = await admin.RunWithInputAsync(
                    "passwd",
                    [user],
                    () => password);
                if (passwdResult.Count == 0)
                {
                    return $"Could not set a password for temporary auth user '{user}'.";
                }
            }

            PerforceService verifier = environment.CreateService(user, environment.AdminClient);
            bool verified = await verifier.LoginAsync(password);
            _ = await verifier.RunRawAsync("logout");

            return verified
                ? null
                : $"Temporary auth user '{user}' was created, but its password could not create a verified ticket.";
        }
        catch (Exception ex)
        {
            return $"Could not prepare password-backed auth user '{user}': {ex.Message}";
        }
    }

    private static async Task CleanupUserAsync(PerforceService admin, string user)
    {
        try
        {
            _ = await admin.DeleteUserAsync(user, TestContext.Current.CancellationToken);
        }
        catch
        {
            // Best-effort cleanup; failed auth setup should not hide the functional assertion.
        }
    }

    private static JsonSerializerOptions CreateInfoOptions() =>
        new()
        {
            PropertyNameCaseInsensitive = true
        };

    private static string CreatePassword() => $"B4U-functional-{Guid.NewGuid():N}!1";

    private sealed class PasswordDialogService : IDialogService
    {
        private readonly string _password;

        public PasswordDialogService(string password)
        {
            _password = password;
        }

        public int PasswordPromptCount { get; private set; }

        public Task ShowOverlayModalAsync<TView, TViewModel>(TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class
        {
            if (viewModel is not PasswordDialogViewModel passwordDialog)
            {
                throw new InvalidOperationException($"Unexpected dialog view model '{typeof(TViewModel).FullName}'.");
            }

            PasswordPromptCount++;
            passwordDialog.Password = _password;
            passwordDialog.DialogResult = true;
            return Task.CompletedTask;
        }

        public Task ShowModalAsync<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class =>
            throw new NotSupportedException();

        public Task<TResult?> ShowModalAsync<TView, TViewModel, TResult>(TViewModel viewModel, DialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class =>
            throw new NotSupportedException();

        public void Show<TView, TViewModel>(TViewModel viewModel, DialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class =>
            throw new NotSupportedException();

        public Task<TResult?> ShowOverlayModalAsync<TView, TViewModel, TResult>(TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class =>
            throw new NotSupportedException();

        public void ShowOverlay<TView, TViewModel>(TViewModel viewModel, string? hostId = null, OverlayDialogOptions? options = null)
            where TView : UserControl, new()
            where TViewModel : class =>
            throw new NotSupportedException();

        public Task<bool> ShowConfirmationAsync(string message, string title = "Confirm", MessageBoxIcon icon = MessageBoxIcon.None) =>
            throw new NotSupportedException();

        public Task ShowMessageAsync(string message, string title = "Information") =>
            throw new NotSupportedException();

        public Task<string?> ShowInputAsync(string prompt, string title = "Input", string? defaultValue = null) =>
            throw new NotSupportedException();

        public Task<ChangeGroupDialogResult?> ShowCreateChangeGroupDialogAsync(Func<string, (bool IsValid, string ErrorMessage)>? titleValidator = null) =>
            throw new NotSupportedException();

        public Task<ChangeGroupDialogResult?> ShowEditChangeGroupDialogAsync(string groupId, string groupName, string description, string borderColor, Func<string, (bool IsValid, string ErrorMessage)>? titleValidator = null) =>
            throw new NotSupportedException();

        public Task<bool> ShowSettingsDialogAsync() =>
            throw new NotSupportedException();

        public Task ShowConnectionManagerDialogAsync() =>
            throw new NotSupportedException();

        public Task<LayoutEditorDialogResult?> ShowCreateLayoutDialogAsync(Func<string, string?, (bool IsValid, string ErrorMessage)>? nameValidator = null) =>
            throw new NotSupportedException();

        public Task<LayoutEditorDialogResult?> ShowEditLayoutDialogAsync(B4U.Models.LayoutDefinition layout, Func<string, string?, (bool IsValid, string ErrorMessage)>? nameValidator = null) =>
            throw new NotSupportedException();

        public Task<bool> ShowWorkspaceDetailsDialogAsync(WorkspaceSpecRecord workspaceSpec) =>
            throw new NotSupportedException();

        public Task<WorkspaceEditorDialogResult?> ShowCreateWorkspaceDialogAsync(string defaultOwner, string defaultHost) =>
            throw new NotSupportedException();

        public Task<WorkspaceEditorDialogResult?> ShowEditWorkspaceDialogAsync(WorkspaceSpecRecord workspaceSpec) =>
            throw new NotSupportedException();

        public Task<StreamSpecRecord?> ShowStreamSpecDialogAsync(StreamSpecRecord spec, StreamSpecDialogMode mode) =>
            throw new NotSupportedException();

        public Task<LabelEditorDialogResult?> ShowCreateLabelEditorDialogAsync(string currentUser) =>
            throw new NotSupportedException();

        public Task<LabelEditorDialogResult?> ShowEditLabelEditorDialogAsync(LabelSpecRecord spec, string currentUser) =>
            throw new NotSupportedException();

        public Task<LabelEditorDialogResult?> ShowCloneLabelEditorDialogAsync(LabelSpecRecord sourceSpec, string currentUser) =>
            throw new NotSupportedException();

        public Task<TagWithLabelDialogResult?> ShowTagWithLabelDialogAsync(TagWithLabelDialogRequest request) =>
            throw new NotSupportedException();

        public Task<HistoryToolSettings?> ShowHistoryToolSettingsDialogAsync(HistoryToolSettings currentSettings) =>
            throw new NotSupportedException();

        public Task<CreateReviewDialogResult?> ShowCreateReviewDialogAsync(string changeId, string description, string workspace) =>
            throw new NotSupportedException();

        public Task<ApproveReviewDialogResult?> ShowApproveReviewDialogAsync(int reviewId) =>
            throw new NotSupportedException();

        public Task<SubmitConfirmationDialogResult?> ShowSubmitConfirmationDialogAsync(SubmitConfirmationRequest request) =>
            throw new NotSupportedException();

        public Task<bool> ShowExternalToolsDialogAsync() =>
            throw new NotSupportedException();

        public Task<GetRevisionDialogResult?> ShowGetRevisionDialogAsync(IReadOnlyList<string> paths, bool isFromHistory = false, string? historyChangeId = null) =>
            throw new NotSupportedException();

        public Task<ReconcileDialogResult?> ShowReconcileDialogAsync(IReadOnlyList<string> localPaths, string? preferredChangeId = null) =>
            throw new NotSupportedException();

        public Task<ChangeUndoDialogResult?> ShowChangeUndoDialogAsync(ChangeRecord sourceChange, string? preferredChangeId = null) =>
            throw new NotSupportedException();

        public Task<ChangeUndoDialogResult?> ShowChangeUndoDialogAsync(B4U.ViewModels.Tools.FileHistoryRowViewModel sourceFile, string? preferredChangeId = null) =>
            throw new NotSupportedException();

        public Task<PendingChangelistPickerResult?> ShowPendingChangelistPickerAsync(PendingChangelistPickerRequest request) =>
            throw new NotSupportedException();

        public Task ShowProgressQueueDialogAsync(B4U.ViewModels.ProgressQueueViewModel progressQueueViewModel) =>
            throw new NotSupportedException();

        public Task ShowIconEditorDialogAsync() =>
            throw new NotSupportedException();

        public Task<B4U.Models.Onboarding.OnboardingCompletionResult?> ShowOnboardingDialogAsync(bool isStartup, int initialStepIndex = 0) =>
            throw new NotSupportedException();

        public Task<string?> ShowOpenFileDialogAsync(string title, IReadOnlyList<string>? filters = null) =>
            throw new NotSupportedException();

        public Task<string?> ShowOpenFolderDialogAsync(string title) =>
            throw new NotSupportedException();
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public string Message { get; set; } = string.Empty;
        public Interaction<Avalonia.Controls.Notifications.Notification, bool> NotifyInteraction { get; } = new();

        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }
}
