using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI.SourceGenerators;
using Serilog;

namespace B4U.ViewModels.Dialogs;

public partial class StreamSpecDialogViewModel : DialogViewModelBase
{
    public StreamSpecDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        StreamSpecRecord spec,
        bool isReadOnly)
        : base(logger, notificationService)
    {
        Spec = spec;
        IsReadOnly = isReadOnly;
        Title = isReadOnly ? $"Stream Spec: {spec.Stream}" : $"Edit Stream Spec: {spec.Stream}";
        RawSpecText = spec.RawSpecText;
    }

    public StreamSpecRecord Spec { get; }
    public bool IsReadOnly { get; }
    public string Title { get; }

    [Reactive] private string _rawSpecText = string.Empty;
}
