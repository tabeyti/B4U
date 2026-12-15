using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using B4U.Configuration;
using B4U.Services.Base;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Tools.Pending;

public partial class OpenedFilesGridViewModel : PendingChangeGridViewModel
{
    [Reactive] private bool _isOnlyUnresolved = false;
    [Reactive] private bool _isOnlyOutOfDate = false;

    /// <summary>
    /// Gets the header text shown by the shared file-grid control.
    /// </summary>
    public override string HeaderText => "Opened Files";

    /// <inheritdoc />
    public override string EmptyMessage => "No open files match this view.";

    /// <summary>
    /// Gets the loading message shown by the shared file-grid control.
    /// </summary>
    public override string LoadingMessage => "Loading Opened Files";

    /// <summary>
    /// Gets the drag/drop control identifier used by the pending file-grid behaviors.
    /// </summary>
    public override string DragDropControlId => "OpenedFilesGrid";

    public OpenedFilesGridViewModel(UserSettings userSettings, IFileOpenService fileOpenService)
        : base(userSettings, fileOpenService)
    {
    }

    /// <summary>
    /// Opens the selected file locally (opened files are on the local filesystem).
    /// </summary>
    public override async Task OpenSelectedFile()
    {
        if (SelectedFile == null || string.IsNullOrWhiteSpace(SelectedFile.DepotFile))
            return;

        // Opened files should be opened locally
        await FileOpenService.OpenFileInEditorAsync(SelectedFile.DepotFile, isLocal: true);
    }

    protected override void CreateTreeView()
    {
        FilesSource = new FlatTreeDataGridSource<PendingFileViewModel>(DisplayableItems)
        {
            Columns =
            {
                new TemplateColumn<PendingFileViewModel>(
                    "Action",
                    "ActionCell",
                    "ActionCell",
                    new GridLength(IndicatorColumnWidth)),
                new TemplateColumn<PendingFileViewModel>(
                    "Status",
                    "StatusCell",
                    "StatusCell",
                    new GridLength(IndicatorColumnWidth)),
                new TemplateColumn<PendingFileViewModel>(
                    "Path",
                    "PathCell",
                    "PathCell",
                    new GridLength(1, GridUnitType.Star))
            }
        };
        ConfigureRowSelection();
    }
}
