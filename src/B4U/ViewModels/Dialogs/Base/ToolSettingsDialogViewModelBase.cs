using B4U.Common;
using B4U.Configuration.Base;
using B4U.Services.Base;
using ReactiveUI.SourceGenerators;
using Serilog;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs.Base;

/// <summary>
/// Base class for tool settings dialog ViewModels.
/// Provides common functionality for tool-specific settings dialogs.
/// </summary>
/// <typeparam name="TSettings">The tool settings type implementing IToolSettings</typeparam>
public abstract partial class ToolSettingsDialogViewModelBase<TSettings> : DialogViewModelBase
    where TSettings : class, IToolSettings, new()
{
    /// <summary>
    /// The display title for the settings dialog header.
    /// </summary>
    public abstract string SettingsTitle { get; }

    /// <summary>
    /// The icon key for the settings dialog header (e.g., "mdi-cog-outline").
    /// </summary>
    public virtual string SettingsIconKey => AppIconKeys.ActionSettingsOutline;

    protected ToolSettingsDialogViewModelBase(ILogger logger, INotificationService notificationService)
        : base(logger, notificationService)
    {
    }

    /// <summary>
    /// Applies the current dialog values to the provided settings object.
    /// Called when the user confirms the dialog.
    /// </summary>
    /// <param name="settings">The settings object to update</param>
    protected abstract void ApplyToSettings(TSettings settings);

    /// <summary>
    /// Loads values from the provided settings object into the dialog.
    /// Called during initialization.
    /// </summary>
    /// <param name="settings">The settings object to read from</param>
    protected abstract void LoadFromSettings(TSettings settings);

    /// <summary>
    /// Initializes the dialog with the provided settings.
    /// </summary>
    /// <param name="settings">The settings to load</param>
    public void Initialize(TSettings settings)
    {
        LoadFromSettings(settings);
    }

    /// <summary>
    /// Builds the result settings object with current dialog values.
    /// </summary>
    /// <returns>A new settings object with the dialog values applied</returns>
    public TSettings BuildResultSettings()
    {
        var settings = new TSettings();
        ApplyToSettings(settings);
        return settings;
    }
}
