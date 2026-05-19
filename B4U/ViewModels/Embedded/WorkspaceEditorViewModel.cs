using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels;
using ReactiveUI.SourceGenerators;
using Serilog;
using System.Threading.Tasks;

namespace B4U.ViewModels.Embedded;

/// <summary>
/// Reusable workspace editor content that can be embedded in other views or hosted in a dialog shell.
/// </summary>
public partial class WorkspaceEditorViewModel : ViewModelBase
{
    [Reactive] private bool _isEditMode;
    [Reactive] private string _workspaceName = string.Empty;
    [Reactive] private string _owner = string.Empty;
    [Reactive] private string _host = string.Empty;
    [Reactive] private string _root = string.Empty;
    [Reactive] private string _description = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkspaceEditorViewModel"/> class.
    /// </summary>
    public WorkspaceEditorViewModel(string defaultOwner, string defaultHost)
    {
        Owner = defaultOwner;
        Host = defaultHost;
    }

    /// <summary>
    /// Populates the editor for an existing workspace.
    /// </summary>
    public void PopulateForEdit(WorkspaceSpecRecord spec)
    {
        IsEditMode = true;
        WorkspaceName = spec.Client;
        Owner = spec.Owner;
        Host = spec.Host;
        Root = spec.Root;
        Description = spec.Description;
    }

    /// <summary>
    /// Builds the workspace spec represented by the current editor state.
    /// </summary>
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

    /// <summary>
    /// Validates the current editor state.
    /// </summary>
    public Task<bool> ValidateAsync(INotificationService notificationService)
    {
        if (string.IsNullOrWhiteSpace(WorkspaceName))
        {
            _ = notificationService.NotifyWarning("Workspace name is required.");
            return Task.FromResult(false);
        }

        if (string.IsNullOrWhiteSpace(Root))
        {
            _ = notificationService.NotifyWarning("Workspace root is required.");
            return Task.FromResult(false);
        }

        return Task.FromResult(true);
    }
}
