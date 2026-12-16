using B4U.Common;
using B4U.Configuration;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI.SourceGenerators;
using Serilog;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// ViewModel for the History tool settings dialog.
/// </summary>
public partial class HistoryToolSettingsDialogViewModel : ToolSettingsDialogViewModelBase<HistoryToolSettings>
{
    [Reactive] private bool _bindToSubmittedInstance;
    [Reactive] private int _maxResults;

    /// <inheritdoc />
    public override string SettingsTitle => "History Tool Settings";

    /// <inheritdoc />
    public override string SettingsIconKey => AppIconKeys.ToolHistory;

    public HistoryToolSettingsDialogViewModel(ILogger logger, INotificationService notificationService)
        : base(logger, notificationService)
    {
    }

    /// <inheritdoc />
    protected override void LoadFromSettings(HistoryToolSettings settings)
    {
        BindToSubmittedInstance = settings.BindToSubmittedInstance;
        MaxResults = NormalizeResultLimit(settings.MaxResults);
    }

    /// <inheritdoc />
    protected override void ApplyToSettings(HistoryToolSettings settings)
    {
        settings.BindToSubmittedInstance = BindToSubmittedInstance;
        settings.MaxResults = NormalizeResultLimit(MaxResults);
    }

    /// <inheritdoc />
    protected override Task<bool> ValidateAsync()
    {
        MaxResults = NormalizeResultLimit(MaxResults);
        return Task.FromResult(true);
    }

    private static int NormalizeResultLimit(int value)
    {
        if (value < HistoryToolSettings.MinMaxResults)
        {
            return HistoryToolSettings.MinMaxResults;
        }

        if (value > HistoryToolSettings.MaxMaxResults)
        {
            return HistoryToolSettings.MaxMaxResults;
        }

        return value;
    }
}
