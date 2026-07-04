using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using B4U.Models.Notifications;
using B4U.Services.Base;
using CommunityToolkit.WinUI.Notifications;
using Serilog;

namespace B4U.Platform.Windows;

/// <summary>
/// Windows native toast notification backend.
/// </summary>
public sealed class WindowsNativeNotificationService : INativeNotificationService
{
    private static readonly string AppLogoOverridePath = Path.Combine("Assets", "48.png");

    private readonly ILogger _logger;
    private readonly SemaphoreSlim _initializeLock = new(1, 1);
    private bool _initialized;
    private bool _isAvailable;
    private string _availabilityStatus = "Windows native notifications have not been initialized.";

    /// <summary>
    /// Initializes a new instance of the <see cref="WindowsNativeNotificationService"/> class.
    /// </summary>
    public WindowsNativeNotificationService(ILogger logger)
    {
        _logger = logger;
    }

    /// <inheritdoc />
    public bool IsAvailable => _isAvailable;

    /// <inheritdoc />
    public string PlatformName => "Windows";

    /// <inheritdoc />
    public string AvailabilityStatus => _availabilityStatus;

    /// <inheritdoc />
    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            return;
        }

        await _initializeLock.WaitAsync();
        try
        {
            if (_initialized)
            {
                return;
            }

            if (!OperatingSystem.IsWindowsVersionAtLeast(10))
            {
                _availabilityStatus = "Windows native notifications require Windows 10 or later.";
                _initialized = true;
                return;
            }

            ToastNotificationManagerCompat.OnActivated += OnActivated;
            ToastNotificationManagerCompat.CreateToastNotifier();

            _isAvailable = true;
            _availabilityStatus = "Windows native notifications are available.";
            _initialized = true;
            _logger.Information("Windows native notifications initialized");
        }
        catch (Exception ex)
        {
            _isAvailable = false;
            _initialized = true;
            _availabilityStatus = "Windows native notifications failed to initialize.";
            _logger.Warning(ex, "Failed to initialize Windows native notifications");
        }
        finally
        {
            _initializeLock.Release();
        }
    }

    /// <inheritdoc />
    public async Task ShowAsync(AppNotificationRequest request)
    {
        await InitializeAsync();
        if (!_isAvailable)
        {
            return;
        }

        try
        {
            ToastContentBuilder builder = new ToastContentBuilder()
                .AddText(request.Title)
                .AddText(request.Message)
                .AddArgument("category", request.Category.ToString());

            Uri? appLogoOverrideUri = TryCreateAppLogoOverrideUri();
            if (appLogoOverrideUri != null)
            {
                builder.AddAppLogoOverride(appLogoOverrideUri, ToastGenericAppLogoCrop.None, "B4U");
            }

            if (request.Action != null)
            {
                builder.AddArgument("actionKind", request.Action.Kind.ToString());
                if (!string.IsNullOrWhiteSpace(request.Action.Argument))
                {
                    builder.AddArgument("actionArgument", request.Action.Argument);
                }

                if (request.ShowNativeActionButton)
                {
                    builder.AddButton(
                        BuildActionLabel(request.Action.Kind),
                        ToastActivationType.Foreground,
                        BuildActionArgument(request.Action));
                }
            }

            if (request.Severity == AppNotificationSeverity.Error)
            {
                builder.SetToastScenario(ToastScenario.Reminder);
            }

            builder.Show();
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to show Windows native notification: {Title}", request.Title);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        ToastNotificationManagerCompat.OnActivated -= OnActivated;
        _initializeLock.Dispose();
    }

    private void OnActivated(ToastNotificationActivatedEventArgsCompat args)
    {
        _logger.Debug("Windows native notification activated with arguments: {Arguments}", args.Argument);
    }

    private Uri? TryCreateAppLogoOverrideUri()
    {
        string path = Path.Combine(AppContext.BaseDirectory, AppLogoOverridePath);
        if (!File.Exists(path))
        {
            _logger.Debug("Windows native notification app logo override asset was not found at {Path}", path);
            return null;
        }

        return new Uri(path);
    }

    private static string BuildActionLabel(AppNotificationActionKind actionKind) =>
        actionKind switch
        {
            AppNotificationActionKind.OpenPending => "Open Pending",
            AppNotificationActionKind.OpenProgressDetails => "Open Progress",
            AppNotificationActionKind.OpenCommandLog => "Open Command Log",
            AppNotificationActionKind.OpenConnectionManager => "Open Connections",
            AppNotificationActionKind.OpenCodeReview => "Open Review",
            _ => "Open B4U"
        };

    private static string BuildActionArgument(AppNotificationAction action) =>
        string.IsNullOrWhiteSpace(action.Argument)
            ? $"actionKind={Uri.EscapeDataString(action.Kind.ToString())}"
            : $"actionKind={Uri.EscapeDataString(action.Kind.ToString())};actionArgument={Uri.EscapeDataString(action.Argument)}";
}
