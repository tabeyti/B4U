using Avalonia.Controls;
using B4U.Perforce.Records;
using B4U.Services.Base;
using System.Collections.Generic;
using System.Linq;

namespace B4U.Services.ContextMenus;

internal sealed class LabelFilesContextMenuBuilder : FileContextMenuBuilderBase
{
    public LabelFilesContextMenuBuilder(
        IFileContextMenuCommandRelay commandRelay,
        IClipboardService clipboardService,
        INotificationService notificationService)
        : base(commandRelay, clipboardService, notificationService)
    {
    }

    public void Build(MenuFlyout flyout, IReadOnlyList<FilesFileRecord> files, IReadOnlyList<string> depotFiles)
    {
        AddShowInNavigatorAction(flyout, depotFiles);
        AddShowInHistoryAction(flyout, depotFiles);
        AddShowInRevisionGraphAction(flyout, depotFiles);
        AddDiffAgainstWorkspaceAction(flyout, files);
        AddCopyDepotPathsAction(flyout, depotFiles);
        AddCopyRevisionSpecsAction(flyout, files);
    }

    private void AddDiffAgainstWorkspaceAction(MenuFlyout flyout, IReadOnlyList<FilesFileRecord> files)
    {
        bool canRun = TryBuildRevisionSpecs(files, out IReadOnlyList<string> specs) && specs.Count == 1;
        AddAsyncMenuItem(flyout, "Diff against workspace", ToMenuIcon("AppIcon.Action.Diff"), canRun, async () =>
        {
            if (specs.Count == 1)
            {
                await CommandRelay.DiffAgainstWorkspaceAsync(specs[0]);
            }
        });
    }

    private void AddCopyRevisionSpecsAction(MenuFlyout flyout, IReadOnlyList<FilesFileRecord> files)
    {
        bool canRun = TryBuildRevisionSpecs(files, out IReadOnlyList<string> specs);
        AddAsyncMenuItem(
            flyout,
            specs.Count > 1 ? "Copy revision specs" : "Copy revision spec",
            ToMenuIcon("AppIcon.Action.Copy"),
            canRun,
            async () => await ClipboardService.SetTextAsync(string.Join(System.Environment.NewLine, specs)));
    }

    private static bool TryBuildRevisionSpecs(IReadOnlyList<FilesFileRecord> files, out IReadOnlyList<string> specs)
    {
        specs = files
            .Where(file => !string.IsNullOrWhiteSpace(file.DepotFile) && !string.IsNullOrWhiteSpace(file.Rev))
            .Select(file => $"{file.DepotFile}#{file.Rev}")
            .Distinct()
            .ToList();

        return specs.Count > 0;
    }
}
