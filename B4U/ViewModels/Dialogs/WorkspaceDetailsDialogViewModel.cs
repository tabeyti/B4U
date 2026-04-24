using DynamicData;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI.SourceGenerators;
using Serilog;
using System.Collections.ObjectModel;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Read-only workspace details dialog with optional transition to edit flow.
/// </summary>
public partial class WorkspaceDetailsDialogViewModel : DialogViewModelBase
{
    [Reactive] private string _workspaceName = string.Empty;
    [Reactive] private string _owner = string.Empty;
    [Reactive] private string _host = string.Empty;
    [Reactive] private string _root = string.Empty;
    [Reactive] private string _stream = string.Empty;
    [Reactive] private string _submitOptions = string.Empty;
    [Reactive] private string _lineEnd = string.Empty;
    [Reactive] private string _description = string.Empty;
    [Reactive] private string _viewText = string.Empty;
    [Reactive] private bool _editRequested;
    public ObservableCollection<string> Options { get; } = [];

    public WorkspaceDetailsDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        WorkspaceSpecRecord spec)
        : base(logger, notificationService)
    {
        Options.AddRange(spec.Options.Split(' ', System.StringSplitOptions.RemoveEmptyEntries));
        WorkspaceName = spec.Client;
        Owner = spec.Owner;
        Host = spec.Host;
        Root = spec.Root;
        Stream = spec.Stream;
        SubmitOptions = spec.SubmitOptions;
        LineEnd = spec.LineEnd;
        Description = spec.Description;
        ViewText = spec.ViewText;
    }

    [ReactiveCommand]
    private void Edit()
    {
        EditRequested = true;
        DialogResult = true;
        Close();
    }

    protected override Task<bool> ValidateAsync() => Task.FromResult(true);
}
