using B4U.Models;
using B4U.Perforce.Records;
using B4U.ViewModels.Tools;
using B4U.ViewModels.Tools.Pending;
using System.Collections.Generic;

namespace B4U.Services.ContextMenus;

internal abstract record FileContextMenuSelection(
    ExternalToolContext ExternalToolContext,
    IReadOnlyList<string> DepotFiles,
    IReadOnlyList<string> NavPaths,
    IReadOnlyList<PendingFileViewModel> FileItems);

internal sealed record NavigatorDepotSelection(
    IReadOnlyList<NavTreeItemViewModel> SelectedItems,
    IReadOnlyList<string> NavPaths)
    : FileContextMenuSelection(ExternalToolContext.DepotTree, [], NavPaths, []);

internal sealed record NavigatorWorkspaceSelection(
    IReadOnlyList<WorkspacesTreeItemViewModel> SelectedItems)
    : FileContextMenuSelection(ExternalToolContext.DepotTree, [], [], []);

internal sealed record OpenedFilesSelection(
    IReadOnlyList<PendingFileViewModel> FileItems,
    IReadOnlyList<string> DepotFiles)
    : FileContextMenuSelection(ExternalToolContext.OpenedFiles, DepotFiles, [], FileItems);

internal sealed record ShelvedFilesSelection(
    IReadOnlyList<PendingFileViewModel> FileItems,
    IReadOnlyList<string> DepotFiles)
    : FileContextMenuSelection(ExternalToolContext.ShelvedFiles, DepotFiles, [], FileItems);

internal sealed record SubmittedFilesSelection(
    IReadOnlyList<DescribeFile> DescribedFiles,
    IReadOnlyList<string> DepotFiles,
    ChangeDetailsViewModel ChangeDetailsViewModel)
    : FileContextMenuSelection(ExternalToolContext.SubmittedChange, DepotFiles, [], []);

internal sealed record LabelFilesSelection(
    IReadOnlyList<FilesFileRecord> Files,
    IReadOnlyList<string> DepotFiles)
    : FileContextMenuSelection(ExternalToolContext.None, DepotFiles, [], []);

internal sealed record UnknownFileContextMenuSelection(
    IReadOnlyList<string> DepotFiles,
    IReadOnlyList<string> NavPaths,
    IReadOnlyList<PendingFileViewModel> FileItems)
    : FileContextMenuSelection(ExternalToolContext.None, DepotFiles, NavPaths, FileItems);
