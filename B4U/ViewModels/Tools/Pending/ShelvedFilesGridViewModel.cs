using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using DynamicData;
using B4U.Configuration;
using B4U.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;

namespace B4U.ViewModels.Tools.Pending;

public partial class ShelvedFilesGridViewModel : PendingChangeGridViewModel
{
    private readonly Func<IFileContextMenuCommandRelay?>? _commandRelayAccessor;

    /// <summary>
    /// Gets the header text shown by the shared file-grid control.
    /// </summary>
    public override string HeaderText => "Shelved Files";

    /// <inheritdoc />
    public override string EmptyMessage => "No shelved files match this view.";

    /// <summary>
    /// Gets the loading message shown by the shared file-grid control.
    /// </summary>
    public override string LoadingMessage => "Loading Shelved Files";

    /// <summary>
    /// Gets the command invoked by the shared file-grid control when Delete is pressed.
    /// </summary>
    public override ICommand? DeleteSelectedItemsCommand => DeleteSelectedShelvedFilesCommand;

    /// <summary>
    /// Initializes a new instance of the <see cref="ShelvedFilesGridViewModel"/> class.
    /// </summary>
    public ShelvedFilesGridViewModel(
        UserSettings userSettings,
        IFileOpenService fileOpenService,
        IFileContextMenuCommandRelay? commandRelay = null)
        : this(userSettings, fileOpenService, commandRelay is null ? null : () => commandRelay)
    {
    }

    public ShelvedFilesGridViewModel(
        UserSettings userSettings,
        IFileOpenService fileOpenService,
        Func<IFileContextMenuCommandRelay?>? commandRelayAccessor)
        : base(userSettings, fileOpenService)
    {
        _commandRelayAccessor = commandRelayAccessor;
    }

    protected override string GetFileKey(PendingFileViewModel file) => file.StableKey;

    /// <summary>
    /// Deletes all selected shelved files.
    /// </summary>
    [ReactiveCommand]
    public async Task DeleteSelectedShelvedFiles()
    {
        IReadOnlyList<string> depotFiles = SelectedFiles
            .Select(static file => file.DepotFile)
            .Where(static depotFile => !string.IsNullOrWhiteSpace(depotFile))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (depotFiles.Count == 0)
        {
            return;
        }

        CommandResult result = await DeleteShelvedFilesAsync(depotFiles);
        await ApplyRefreshPlanAsync(result.Refresh);
    }

    /// <summary>
    /// Dispatches the selected shelved files to the workflow layer.
    /// </summary>
    protected virtual Task<CommandResult> DeleteShelvedFilesAsync(IReadOnlyList<string> depotFiles) =>
        _commandRelayAccessor?.Invoke() is not { } commandRelay
            ? Task.FromResult(new CommandResult { Success = false, Message = "Delete shelved files is unavailable." })
            : commandRelay.DeleteShelvedFilesAsync(depotFiles);

    /// <summary>
    /// Applies any refresh plan returned by the delete operation.
    /// </summary>
    protected virtual Task ApplyRefreshPlanAsync(RefreshPlan? refreshPlan) =>
        _commandRelayAccessor?.Invoke()?.ApplyRefreshPlanAsync(refreshPlan) ?? Task.CompletedTask;
}
