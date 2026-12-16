using System.Collections.ObjectModel;
using B4U.Perforce.Records;
using B4U.ViewModels;
using DynamicData;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Embedded;

/// <summary>
/// Reusable read-only workspace details content.
/// </summary>
public partial class WorkspaceDetailsViewModel : ViewModelBase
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

    /// <summary>
    /// Gets the parsed workspace options.
    /// </summary>
    public ObservableCollection<string> Options { get; } = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="WorkspaceDetailsViewModel"/> class.
    /// </summary>
    public WorkspaceDetailsViewModel(WorkspaceSpecRecord spec)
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
}
