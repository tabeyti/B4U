using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Controls.Selection;
using B4U.Configuration;
using B4U.Perforce.Records;
using DynamicData;
using System.Collections.Generic;

namespace B4U.ViewModels.Tools;

/// <summary>
/// Flat-file grid view model for label file listings.
/// </summary>
public sealed class LabelFilesGridViewModel : FlatFileGridViewModelBase<FilesFileRecord>
{
    public FlatTreeDataGridSource<FilesFileRecord> FilesSource { get; }

    /// <summary>
    /// Gets the grid source exposed to <see cref="B4U.Controls.FlatFileGridControl"/>.
    /// </summary>
    public override ITreeDataGridSource? GridSource => FilesSource;

    /// <summary>
    /// Gets the header text shown above the label files grid.
    /// </summary>
    public override string HeaderText => "Label Files";

    /// <summary>
    /// Gets the loading message shown while the label files grid loads.
    /// </summary>
    public override string LoadingMessage => "Loading label files...";

    public override bool CanUserSortColumns => true;
    public override bool ShowNameOnlyToggle => true;
    public override bool CanCollapseContent => true;
    public override bool ShowTypeFilter => true;
    public override bool ShowActionFilter => true;
    public override string TextFilterWatermark => "Filter by depot path";

    public LabelFilesGridViewModel(UserSettings userSettings)
        : base(userSettings)
    {
        Title = "Label Files";
        FilesSource = new FlatTreeDataGridSource<FilesFileRecord>(DisplayableItems)
        {
            Columns =
            {
                new TemplateColumn<FilesFileRecord>("Action", "LabelFileActionCell", width: new GridLength(60)),
                new TextColumn<FilesFileRecord, string>("Rev", x => x.Rev, width: new GridLength(55)),
                new TextColumn<FilesFileRecord, string>("Change", x => x.Change, width: new GridLength(85)),
                new TemplateColumn<FilesFileRecord>("Depot Path", "LabelFilePathCell", width: new GridLength(1, GridUnitType.Star)),
                new TextColumn<FilesFileRecord, string>("Type", x => x.Type, width: new GridLength(110)),
            }
        };

        FilesSource.RowSelection!.SingleSelect = true;
    }

    public void SetFiles(IReadOnlyList<FilesFileRecord> files)
    {
        FilesSource.RowSelection?.Clear();
        ReplaceAllItems(files);
    }

    public override void Clear()
    {
        FilesSource.RowSelection?.Clear();
        base.Clear();
    }

    protected override void ApplyDisplayableItems(IReadOnlyList<FilesFileRecord> pagedItems)
    {
        FilesSource?.RowSelection?.Clear();
        base.ApplyDisplayableItems(pagedItems);
    }

    protected override string GetItemPath(FilesFileRecord item) => item.DepotFile;

    protected override string GetItemAction(FilesFileRecord item) => item.Action;

    protected override string GetItemType(FilesFileRecord item) => item.Type;
}
