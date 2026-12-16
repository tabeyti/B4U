using Avalonia.Controls;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Tools;
using System.Collections.Generic;
using System.Linq;

namespace B4U.Services.ContextMenus;

internal sealed class SubmittedFilesContextMenuBuilder : FileContextMenuBuilderBase
{
    public SubmittedFilesContextMenuBuilder(
        IFileContextMenuCommandRelay commandRelay,
        IClipboardService clipboardService,
        INotificationService notificationService)
        : base(commandRelay, clipboardService, notificationService)
    {
    }

    public void Build(
        MenuFlyout flyout,
        IReadOnlyList<DescribeFile> describedFiles,
        IReadOnlyList<string> describedDepotFiles,
        ChangeDetailsViewModel changeDetailsViewModel)
    {
        AddOpenAction(flyout, describedDepotFiles, isLocal: false);
        AddSeparator(flyout);
        AddShowInActions(flyout, describedDepotFiles);
        AddBlameAction(flyout, describedFiles);
        AddSeparator(flyout);
        AddDiffAgainstPreviousRevisionAction(flyout, describedFiles, changeDetailsViewModel);
        AddDiffAgainstWorkspaceRevisionAction(flyout, describedFiles);
        AddOpenSubmittedDiffInNewTabAction(flyout, describedFiles, changeDetailsViewModel);
        AddDiffAgainstLatestSubmittedRevisionAction(flyout, describedFiles);
        AddSeparator(flyout);
        AddTagWithLabelAction(flyout, describedFiles);
        AddCopyDepotPathsAction(flyout, describedDepotFiles);
        AddCopyLocalPathsAction(flyout, describedDepotFiles);
    }

    private void AddBlameAction(MenuFlyout flyout, IReadOnlyList<DescribeFile> describedFiles)
    {
        IReadOnlyList<string> revisionSpecs = BuildSubmittedRevisionSpecs(describedFiles);
        bool canRun = revisionSpecs.Count == 1;
        AddAsyncMenuItem(flyout, "Blame at revision", ToMenuIcon("AppIcon.Tool.Blame"), canRun, async () =>
        {
            if (canRun)
            {
                await CommandRelay.ShowBlameAsync(B4U.Perforce.Models.BlameRequest.ForFileSpec(revisionSpecs[0]));
            }
        });
    }

    private void AddOpenSubmittedDiffInNewTabAction(
        MenuFlyout flyout,
        IReadOnlyList<DescribeFile> describedFiles,
        ChangeDetailsViewModel changeDetailsViewModel)
    {
        bool canRun = describedFiles.Count >= 1
            && describedFiles.All(file => !string.IsNullOrWhiteSpace(file.DepotFile))
            && !string.IsNullOrWhiteSpace(changeDetailsViewModel.ChangeNumber);

        AddAsyncMenuItem(
            flyout,
            "Open diff in new tab",
            ToMenuIcon("AppIcon.Action.OpenInNewTab"),
            canRun,
            async () =>
            {
                if (!canRun)
                {
                    return;
                }

                DescribeFile file = describedFiles[0];
                await CommandRelay.OpenDiffRequestInNewTabAsync(Models.DiffRequest.ForSubmittedChange(file.DepotFile, changeDetailsViewModel.ChangeNumber));
            });
    }

    private void AddDiffAgainstPreviousRevisionAction(
        MenuFlyout flyout,
        IReadOnlyList<DescribeFile> describedFiles,
        ChangeDetailsViewModel changeDetailsViewModel)
    {
        bool canRun = describedFiles.Count == 1
            && !string.IsNullOrWhiteSpace(describedFiles[0].DepotFile)
            && !string.IsNullOrWhiteSpace(changeDetailsViewModel.ChangeNumber);

        AddAsyncMenuItem(
            flyout,
            "Diff against previous",
            ToMenuIcon("AppIcon.Action.Diff"),
            canRun,
            async () =>
            {
                if (!canRun)
                {
                    return;
                }

                await RunForEachAsync(
                    describedFiles,
                    file => CommandRelay.ShowDiffRequestAsync(Models.DiffRequest.ForSubmittedChange(file.DepotFile, changeDetailsViewModel.ChangeNumber)));
            });
    }

    private void AddDiffAgainstWorkspaceRevisionAction(MenuFlyout flyout, IReadOnlyList<DescribeFile> describedFiles)
    {
        IReadOnlyList<string> revisionSpecs = BuildSubmittedRevisionSpecs(describedFiles);
        bool canRun = revisionSpecs.Count > 0;
        AddAsyncMenuItem(
            flyout,
            "Diff against workspace",
            ToMenuIcon("AppIcon.Action.Diff"),
            canRun,
            async () =>
            {
                if (!canRun)
                {
                    return;
                }

                await RunForEachAsync(revisionSpecs, CommandRelay.DiffAgainstWorkspaceAsync);
            });
    }

    private void AddDiffAgainstLatestSubmittedRevisionAction(MenuFlyout flyout, IReadOnlyList<DescribeFile> describedFiles)
    {
        IReadOnlyList<(DescribeFile File, string RevisionSpec)> revisionSpecs = BuildSubmittedRevisionSpecPairs(describedFiles);
        bool canRun = revisionSpecs.Count > 0;
        AddAsyncMenuItem(
            flyout,
            "Diff against latest revision",
            ToMenuIcon("AppIcon.Action.Diff"),
            canRun,
            async () =>
            {
                if (!canRun)
                {
                    return;
                }

                await RunForEachAsync(
                    revisionSpecs,
                    pair => CommandRelay.ShowExplicitDiffAsync(pair.RevisionSpec, $"{pair.File.DepotFile}#head"));
            });
    }

    private static IReadOnlyList<string> BuildSubmittedRevisionSpecs(IReadOnlyList<DescribeFile> describedFiles) =>
        BuildSubmittedRevisionSpecPairs(describedFiles)
            .Select(pair => pair.RevisionSpec)
            .ToList();

    private static IReadOnlyList<(DescribeFile File, string RevisionSpec)> BuildSubmittedRevisionSpecPairs(IReadOnlyList<DescribeFile> describedFiles)
    {
        return describedFiles
            .Where(file => !string.IsNullOrWhiteSpace(file.DepotFile) && !string.IsNullOrWhiteSpace(file.Rev))
            .Select(file => (file, $"{file.DepotFile}#{file.Rev}"))
            .ToList();
    }

    private void AddTagWithLabelAction(MenuFlyout flyout, IReadOnlyList<DescribeFile> describedFiles)
    {
        bool canRun = describedFiles.Count > 0
            && describedFiles.All(file => !string.IsNullOrWhiteSpace(file.DepotFile) && !string.IsNullOrWhiteSpace(file.Rev));
        AddAsyncMenuItem(
            flyout,
            "Tag with Label...",
            ToMenuIcon("AppIcon.Tool.Labels"),
            canRun,
            async () => await CommandRelay.ShowTagWithLabelForSubmittedFilesAsync(describedFiles));
    }
}
