using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI.SourceGenerators;
using Serilog;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Dialog for creating or editing a workspace spec.
/// </summary>
public partial class WorkspaceEditorDialogViewModel : DialogViewModelBase
{
    [Reactive] private bool _isEditMode;
    [Reactive] private string _workspaceName = string.Empty;
    [Reactive] private string _owner = string.Empty;
    [Reactive] private string _host = string.Empty;
    [Reactive] private string _root = string.Empty;
    [Reactive] private string _description = string.Empty;

    public WorkspaceEditorDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        string defaultOwner,
        string defaultHost)
        : base(logger, notificationService)
    {
        Owner = defaultOwner;
        Host = defaultHost;
    }

    public void PopulateForEdit(WorkspaceSpecRecord spec)
    {
        IsEditMode = true;
        WorkspaceName = spec.Client;
        Owner = spec.Owner;
        Host = spec.Host;
        Root = spec.Root;
        Description = spec.Description;
    }

    public WorkspaceSpecRecord BuildSpec()
    {
        return new WorkspaceSpecRecord
        {
            Client = WorkspaceName.Trim(),
            Owner = Owner.Trim(),
            Host = Host.Trim(),
            Root = Root.Trim(),
            Description = Description ?? string.Empty
        };
    }

    protected override Task<bool> ValidateAsync()
    {
        if (string.IsNullOrWhiteSpace(WorkspaceName))
        {
            _ = _notificationService.NotifyWarning("Workspace name is required.");
            return Task.FromResult(false);
        }

        if (string.IsNullOrWhiteSpace(Root))
        {
            _ = _notificationService.NotifyWarning("Workspace root is required.");
            return Task.FromResult(false);
        }

        return Task.FromResult(true);
    }
}

public class WorkspaceEditorDialogResult
{
    public bool IsConfirmed { get; set; }
    public WorkspaceSpecRecord WorkspaceSpec { get; set; } = new();
}
