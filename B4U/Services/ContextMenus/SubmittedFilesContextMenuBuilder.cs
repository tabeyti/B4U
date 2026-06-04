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
        AddShowInNavigatorAction(flyout, describedDepotFiles);
        AddShowInHistoryAction(flyout, describedDepotFiles);
        AddShowInRevisionGraphAction(flyout, describedDepotFiles);
        AddBlameAction(flyout, describedFiles);
        AddDiffAgainstPreviousRevisionAction(flyout, describedFiles, changeDetailsViewModel);
        AddDiffAgainstWorkspaceRevisionAction(flyout, describedFiles);
        AddTagWithLabelAction(flyout, describedFiles);
        AddOpenSubmittedDiffInNewTabAction(flyout, describedFiles, changeDetailsViewModel);
        AddDiffAgainstLatestSubmittedRevisionAction(flyout, describedFiles);
        AddCopyDepotPathsAction(flyout, describedDepotFiles);
        AddCopyLocalPathsAction(flyout, describedDepotFiles);
    }

    private void AddBlameAction(MenuFlyout flyout, IReadOnlyList<DescribeFile> describedFiles)
    {
        bool canRun = TryBuildSubmittedRevisionSpec(describedFiles, out string? revisionSpec);
        AddAsyncMenuItem(flyout, "Blame at revision", ToMenuIcon("AppIcon.Tool.Blame"), canRun, async () =>
        {
            if (canRun && !string.IsNullOrWhiteSpace(revisionSpec))
            {
                await CommandRelay.ShowBlameAsync(B4U.Perforce.Models.BlameRequest.ForFileSpec(revisionSpec));
            }
        });
    }

    private void AddOpenSubmittedDiffInNewTabAction(
        MenuFlyout flyout,
        IReadOnlyList<DescribeFile> describedFiles,
        ChangeDetailsViewModel changeDetailsViewModel)
    {
        bool canRun = describedFiles.Count == 1
            && !string.IsNullOrWhiteSpace(describedFiles[0].DepotFile)
            && !string.IsNullOrWhiteSpace(changeDetailsViewModel.ChangeNumber);

        MenuItem item = new()
        {
            Header = "Open diff in new tab",
            Icon = ToMenuIcon("AppIcon.Action.OpenInNewTab"),
            IsEnabled = canRun
        };

        item.Click += async (_, _) => await SafeRun(async () =>
        {
            if (!canRun)
            {
                return;
            }

            DescribeFile file = describedFiles[0];
            await CommandRelay.OpenDiffRequestInNewTabAsync(Models.DiffRequest.ForSubmittedChange(file.DepotFile, changeDetailsViewModel.ChangeNumber));
        });

        flyout.Items.Add(item);
    }

    private void AddDiffAgainstPreviousRevisionAction(
        MenuFlyout flyout,
        IReadOnlyList<DescribeFile> describedFiles,
        ChangeDetailsViewModel changeDetailsViewModel)
    {
        bool canRun = describedFiles.Count == 1
            && !string.IsNullOrWhiteSpace(describedFiles[0].DepotFile)
            && !string.IsNullOrWhiteSpace(changeDetailsViewModel.ChangeNumber);

        MenuItem item = new()
        {
            Header = "Diff against previous",
            Icon = ToMenuIcon("AppIcon.Action.Diff"),
            IsEnabled = canRun
        };

        item.Click += async (_, _) => await SafeRun(async () =>
        {
            if (!canRun)
            {
                return;
            }

            DescribeFile file = describedFiles[0];
            await CommandRelay.ShowDiffRequestAsync(Models.DiffRequest.ForSubmittedChange(file.DepotFile, changeDetailsViewModel.ChangeNumber));
        });

        flyout.Items.Add(item);
    }

    private void AddDiffAgainstWorkspaceRevisionAction(MenuFlyout flyout, IReadOnlyList<DescribeFile> describedFiles)
    {
        bool canRun = TryBuildSubmittedRevisionSpec(describedFiles, out string? revisionSpec);
        MenuItem item = new()
        {
            Header = "Diff against workspace",
            Icon = ToMenuIcon("AppIcon.Action.Diff"),
            IsEnabled = canRun
        };

        item.Click += async (_, _) => await SafeRun(async () =>
        {
            if (!canRun || string.IsNullOrWhiteSpace(revisionSpec))
            {
                return;
            }

            await CommandRelay.DiffAgainstWorkspaceAsync(revisionSpec);
        });

        flyout.Items.Add(item);
    }

    private void AddDiffAgainstLatestSubmittedRevisionAction(MenuFlyout flyout, IReadOnlyList<DescribeFile> describedFiles)
    {
        bool canRun = TryBuildSubmittedRevisionSpec(describedFiles, out string? revisionSpec);
        MenuItem item = new()
        {
            Header = "Diff against latest revision",
            Icon = ToMenuIcon("AppIcon.Action.Diff"),
            IsEnabled = canRun
        };

        item.Click += async (_, _) => await SafeRun(async () =>
        {
            if (!canRun || string.IsNullOrWhiteSpace(revisionSpec))
            {
                return;
            }

            string depotFile = describedFiles[0].DepotFile;
            await CommandRelay.ShowExplicitDiffAsync(revisionSpec, $"{depotFile}#head");
        });

        flyout.Items.Add(item);
    }

    private static bool TryBuildSubmittedRevisionSpec(IReadOnlyList<DescribeFile> describedFiles, out string? revisionSpec)
    {
        revisionSpec = null;
        if (describedFiles.Count != 1)
        {
            return false;
        }

        DescribeFile file = describedFiles[0];
        if (string.IsNullOrWhiteSpace(file.DepotFile) || string.IsNullOrWhiteSpace(file.Rev))
        {
            return false;
        }

        revisionSpec = $"{file.DepotFile}#{file.Rev}";
        return true;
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
