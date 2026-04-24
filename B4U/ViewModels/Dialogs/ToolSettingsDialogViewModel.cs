using System.Threading.Tasks;
using B4U.Configuration;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI.SourceGenerators;
using Serilog;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Generic tool settings dialog ViewModel, currently configured for History tool settings.
/// </summary>
public partial class ToolSettingsDialogViewModel : DialogViewModelBase
{
    [Reactive] private bool _bindToSubmittedInstance;
    [Reactive] private int _maxResults;

    public ToolSettingsDialogViewModel(
        bool bindToSubmittedInstance,
        int maxResults,
        ILogger logger,
        INotificationService notificationService)
        : base(logger, notificationService)
    {
        BindToSubmittedInstance = bindToSubmittedInstance;
        MaxResults = NormalizeResultLimit(maxResults);
    }

    public ToolSettingsDialogResult BuildResult()
    {
        return new ToolSettingsDialogResult
        {
            IsConfirmed = DialogResult == true,
            BindToSubmittedInstance = BindToSubmittedInstance,
            MaxResults = NormalizeResultLimit(MaxResults)
        };
    }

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
