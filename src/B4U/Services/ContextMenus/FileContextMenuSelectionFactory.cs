using B4U.Perforce.Records;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Pending;
using System.Collections.Generic;
using System.Linq;

namespace B4U.Services.ContextMenus;

internal sealed class FileContextMenuSelectionFactory
{
    public FileContextMenuSelection Create(object? contextDataContext, IReadOnlyList<object> selectedItems)
    {
        List<PendingFileViewModel> fileItems = selectedItems.OfType<PendingFileViewModel>().ToList();
        List<NavTreeItemViewModel> depotTreeItems = selectedItems.OfType<NavTreeItemViewModel>().ToList();
        List<WorkspacesTreeItemViewModel> workspaceTreeItems = selectedItems.OfType<WorkspacesTreeItemViewModel>().ToList();
        List<string> depotFiles = fileItems
            .Select(f => f.DepotFile)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct()
            .ToList();
        List<string> navPaths = depotTreeItems
            .Select(i => i.Path)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct()
            .ToList();
        List<DescribeFile> describedFiles = selectedItems.OfType<DescribeFile>().ToList();
        List<string> describedDepotFiles = describedFiles
            .Select(f => f.DepotFile)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct()
            .ToList();
        List<FilesFileRecord> labelFiles = selectedItems.OfType<FilesFileRecord>().ToList();
        List<string> labelDepotFiles = labelFiles
            .Select(f => f.DepotFile)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct()
            .ToList();

        return contextDataContext switch
        {
            NavToolViewModel when workspaceTreeItems.Count > 0 => new NavigatorWorkspaceSelection(workspaceTreeItems),
            NavToolViewModel => new NavigatorDepotSelection(depotTreeItems, navPaths),
            OpenedFilesGridViewModel => new OpenedFilesSelection(fileItems, depotFiles),
            ShelvedFilesGridViewModel => new ShelvedFilesSelection(fileItems, depotFiles),
            ChangeDetailsViewModel changeDetailsViewModel => new SubmittedFilesSelection(describedFiles, describedDepotFiles, changeDetailsViewModel),
            LabelFilesGridViewModel => new LabelFilesSelection(labelFiles, labelDepotFiles),
            _ => new UnknownFileContextMenuSelection(depotFiles, navPaths, fileItems)
        };
    }
}
