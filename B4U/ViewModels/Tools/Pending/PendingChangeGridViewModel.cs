using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using DynamicData;
using B4U.Configuration;
using B4U.Perforce.Records;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reactive.Linq;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Avalonia.Controls.Selection;
using B4U.State;

namespace B4U.ViewModels.Tools.Pending;

public abstract partial class PendingChangeGridViewModel : FlatFileGridViewModelBase<PendingFileViewModel>, IFlatFileGridDragSelectionProvider
{
    // Keep the Action and Status headers readable when the path column shrinks.
    protected const double IndicatorColumnWidth = 72;

    private bool _isSyncingSelection;

    /// <summary>
    /// Gets the full file collection. Retained for compatibility with existing tests and callers.
    /// </summary>
    public ObservableCollection<PendingFileViewModel> AllFiles => AllItems;

    /// <summary>
    /// Gets the current paged file collection. Retained for compatibility with existing tests and callers.
    /// </summary>
    public ObservableCollection<PendingFileViewModel> DisplayableFiles => DisplayableItems;

    public ObservableCollection<PendingFileViewModel> SelectedFiles { get; } = [];

    public FlatTreeDataGridSource<PendingFileViewModel> FilesSource { get; protected set; }
    [Reactive] private PendingFileViewModel? _selectedFile;
    [Reactive] private bool _isMultipleSelected;
    protected readonly IFileOpenService FileOpenService;

    /// <summary>
    /// Gets the grid source exposed to the shared file-grid control.
    /// </summary>
    public override ITreeDataGridSource? GridSource => FilesSource;

    /// <summary>
    /// Gets a value indicating whether drag behavior should be attached.
    /// </summary>
    public override bool EnableDragDrop => true;

    /// <summary>
    /// Gets a value indicating whether drop-target behavior should be attached.
    /// </summary>
    public override bool EnableDropTarget => true;

    /// <summary>
    /// Gets the accepted type list for the drop target behavior.
    /// </summary>
    public override string DropTargetAcceptedTypes => nameof(PendingFileViewModel);

    /// <summary>
    /// Gets a value indicating whether the filename-only toggle should be shown.
    /// </summary>
    public override bool ShowNameOnlyToggle => true;

    /// <summary>
    /// Gets a value indicating whether bulk selection actions should be shown.
    /// </summary>
    public override bool ShowSelectionActions => true;

    /// <summary>
    /// Gets a value indicating whether the selected file count should be shown.
    /// </summary>
    public override bool ShowSelectedCount => true;

    /// <summary>
    /// Gets a value indicating whether the pending file section body can be collapsed.
    /// </summary>
    public override bool CanCollapseContent => true;

    /// <summary>
    /// Gets the command invoked when a row is double-clicked.
    /// </summary>
    public override ICommand? RowDoubleTapCommand => OpenSelectedFileCommand;

    /// <summary>
    /// Gets the command that selects every file matching the active filters.
    /// </summary>
    public override ICommand? SelectAllFilteredItemsCommand => SelectAllFilteredFilesCommand;

    /// <summary>
    /// Gets the command that clears selected files across all pages.
    /// </summary>
    public override ICommand? ClearSelectionCommand => ClearFileSelectionCommand;

    protected PendingChangeGridViewModel(UserSettings userSettings, IFileOpenService fileOpenService)
        : base(userSettings)
    {
        FileOpenService = fileOpenService;
        FilesSource = new FlatTreeDataGridSource<PendingFileViewModel>(DisplayableItems);
        CreateTreeView();
    }

    public override void Clear()
    {
        AllItems.Clear();
        DisplayableItems.Clear();
        ClearSelectedFiles();
        SelectedFile = null;
        IsMultipleSelected = false;
        ClearRowSelection();
        ResetTypeOptions();
    }

    public void Update(IReadOnlyList<PendingFileViewModel> files)
    {
        List<string> selectedKeys = CaptureSelectedKeys();
        Update(files, selectedKeys);
    }

    internal void Update(IReadOnlyList<PendingFileViewModel> files, IReadOnlyCollection<string> selectedKeys)
    {
        ReconcileFiles(files);
        RefreshTypeOptions(AllItems);
        RestoreSelection(selectedKeys);
        Refresh();
        EnsureSelectionState(selectedKeys);
    }

    protected virtual void CreateTreeView()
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
                    "Path",
                    "PathCell",
                    "PathCell",
                    new GridLength(1, GridUnitType.Star))
            }
        };
        ConfigureRowSelection();
    }

    protected void ConfigureRowSelection()
    {
        if (FilesSource.RowSelection == null)
        {
            return;
        }

        FilesSource.RowSelection.SingleSelect = false;
        FilesSource.RowSelection.SelectionChanged -= OnRowSelectionChanged;
        FilesSource.RowSelection.SelectionChanged += OnRowSelectionChanged;
    }

    protected virtual void OnRowSelectionChanged(object? s, EventArgs e)
    {
        if (_isSyncingSelection)
        {
            return;
        }

        if (s is not TreeDataGridRowSelectionModel<PendingFileViewModel> source)
        {
            ClearSelectedFiles();
            SelectedFile = null;
            IsMultipleSelected = false;
            return;
        }

        IReadOnlyList<PendingFileViewModel> selectedItems = source.SelectedItems?
            .Where(item => item != null)
            .Cast<PendingFileViewModel>()
            .ToList() ?? [];

        if (selectedItems.Count == 0)
        {
            ClearSelectedFiles();
            SelectedFile = null;
            IsMultipleSelected = false;
            return;
        }

        ReplaceSelectedFiles(selectedItems);
        SelectedFile = source.SelectedItem ?? selectedItems[0];
        IsMultipleSelected = selectedItems.Count > 1;
    }

    protected virtual bool FilterFile(PendingFileViewModel file)
        => base.FilterItem(file);

    protected virtual string GetFileKey(PendingFileViewModel file) => file.DepotFile;

    private void ReconcileFiles(IReadOnlyList<PendingFileViewModel> files)
    {
        Dictionary<string, PendingFileViewModel> existingByKey = AllItems
            .Where(file => !string.IsNullOrWhiteSpace(GetFileKey(file)))
            .ToDictionary(GetFileKey, StringComparer.OrdinalIgnoreCase);
        HashSet<string> incomingKeys = new(StringComparer.OrdinalIgnoreCase);

        for (int index = 0; index < files.Count; index++)
        {
            PendingFileViewModel incoming = files[index];
            string key = GetFileKey(incoming);
            if (string.IsNullOrWhiteSpace(key))
            {
                continue;
            }

            incomingKeys.Add(key);
            if (existingByKey.TryGetValue(key, out PendingFileViewModel? existing))
            {
                existing.UpdateFrom(incoming);
                int currentIndex = AllItems.IndexOf(existing);
                if (currentIndex >= 0 && currentIndex != index)
                {
                    AllItems.Move(currentIndex, index);
                }
            }
            else
            {
                AllItems.Insert(index, incoming);
                existingByKey[key] = incoming;
            }
        }

        for (int index = AllItems.Count - 1; index >= 0; index--)
        {
            string key = GetFileKey(AllItems[index]);
            if (string.IsNullOrWhiteSpace(key) || incomingKeys.Contains(key))
            {
                continue;
            }

            AllItems.RemoveAt(index);
        }
    }

    protected override void ApplyDisplayableItems(IReadOnlyList<PendingFileViewModel> files)
    {
        for (int index = 0; index < files.Count; index++)
        {
            PendingFileViewModel incoming = files[index];
            if (index < DisplayableItems.Count && ReferenceEquals(DisplayableItems[index], incoming))
            {
                continue;
            }

            int currentIndex = DisplayableItems.IndexOf(incoming);
            if (currentIndex >= 0)
            {
                DisplayableItems.RemoveAt(currentIndex);
                DisplayableItems.Insert(index, incoming);
            }
            else
            {
                DisplayableItems.Insert(index, incoming);
            }
        }

        for (int index = DisplayableItems.Count - 1; index >= 0; index--)
        {
            if (index < files.Count)
            {
                continue;
            }

            DisplayableItems.RemoveAt(index);
        }

        _isSyncingSelection = true;
        try
        {
            SyncRowSelection();
        }
        finally
        {
            _isSyncingSelection = false;
        }
    }

    internal List<string> CaptureSelectionKeys()
    {
        return CaptureSelectedKeys();
    }

    /// <inheritdoc />
    public IReadOnlyList<object> GetDragItems(object? draggedItem)
    {
        if (draggedItem is PendingFileViewModel pendingFile &&
            SelectedFiles.Contains(pendingFile))
        {
            return SelectedFiles.Cast<object>().ToList();
        }

        return draggedItem is null ? [] : [draggedItem];
    }

    private List<string> CaptureSelectedKeys()
    {
        if (SelectedFiles.Count > 0)
        {
            return SelectedFiles
                .Select(GetFileKey)
                .Where(key => !string.IsNullOrWhiteSpace(key))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        if (FilesSource.RowSelection?.SelectedItems is { Count: > 0 } selectedItems)
        {
            return selectedItems
                .OfType<PendingFileViewModel>()
                .Select(GetFileKey)
                .Where(key => !string.IsNullOrWhiteSpace(key))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        string? selectedKey = SelectedFile != null ? GetFileKey(SelectedFile) : null;
        return string.IsNullOrWhiteSpace(selectedKey) ? [] : [selectedKey];
    }

    private void RestoreSelection(IReadOnlyCollection<string> selectedKeys)
    {
        if (selectedKeys.Count == 0)
        {
            ClearSelectedFiles();
            SelectedFile = null;
            IsMultipleSelected = false;
            return;
        }

        List<PendingFileViewModel> restored = AllItems
            .Where(file => selectedKeys.Contains(GetFileKey(file), StringComparer.OrdinalIgnoreCase))
            .ToList();

        ReplaceSelectedFiles(restored);
        SelectedFile = restored.Count > 0 ? restored[0] : null;
        IsMultipleSelected = restored.Count > 1;
    }

    private void EnsureSelectionState(IReadOnlyCollection<string> selectedKeys)
    {
        if (selectedKeys.Count == 0 || SelectedFiles.Count > 0 || SelectedFile != null)
        {
            return;
        }

        RestoreSelection(selectedKeys);
    }

    private void SyncRowSelection()
    {
        if (FilesSource?.RowSelection == null) return;

        if (FilesSource.RowSelection is not TreeDataGridRowSelectionModel<PendingFileViewModel> rowSelection)
        {
            return;
        }

        if (SelectedFiles.Count == 0)
        {
            ClearRowSelection();
            return;
        }

        List<int> selectedIndexes = SelectedFiles
            .Select(DisplayableItems.IndexOf)
            .Where(index => index >= 0)
            .Distinct()
            .ToList();

        if (selectedIndexes.Count == 0)
        {
            ClearRowSelection();
            return;
        }

        _isSyncingSelection = true;
        rowSelection.BeginBatchUpdate();
        try
        {
            rowSelection.Clear();
            foreach (int selectedIndex in selectedIndexes)
            {
                rowSelection.Select(new IndexPath(selectedIndex));
            }
        }
        finally
        {
            rowSelection.EndBatchUpdate();
            _isSyncingSelection = false;
        }
    }

    private void ClearRowSelection()
    {
        if (FilesSource.RowSelection is TreeDataGridRowSelectionModel<PendingFileViewModel> rowSelection)
        {
            _isSyncingSelection = true;
            try
            {
                rowSelection.Clear();
            }
            finally
            {
                _isSyncingSelection = false;
            }
        }
    }

    /// <summary>
    /// Selects every file matching the current filters, including files on non-visible pages.
    /// </summary>
    [ReactiveCommand]
    public void SelectAllFilteredFiles()
    {
        List<PendingFileViewModel> filteredFiles = AllItems
            .Where(FilterFile)
            .ToList();

        ReplaceSelectedFiles(filteredFiles);
        SelectedFile = filteredFiles.Count > 0 ? filteredFiles[0] : null;
        IsMultipleSelected = filteredFiles.Count > 1;
        SyncRowSelection();
    }

    /// <summary>
    /// Clears selected files across all pages.
    /// </summary>
    [ReactiveCommand]
    public void ClearFileSelection()
    {
        ClearSelectedFiles();
        SelectedFile = null;
        IsMultipleSelected = false;
        ClearRowSelection();
    }

    private void ReplaceSelectedFiles(IReadOnlyList<PendingFileViewModel> selectedItems)
    {
        ClearSelectedFiles();
        foreach (PendingFileViewModel selectedItem in selectedItems)
        {
            SelectedFiles.Add(selectedItem);
        }

        SelectedCount = SelectedFiles.Count;
    }

    private void ClearSelectedFiles()
    {
        SelectedFiles.Clear();
        SelectedCount = 0;
    }

    /// <summary>
    /// Opens the currently selected file. Override in derived classes to specify behavior.
    /// </summary>
    [ReactiveCommand]
    public virtual async Task OpenSelectedFile()
    {
        if (SelectedFile == null || string.IsNullOrWhiteSpace(SelectedFile.DepotFile))
            return;

        // Default: open as depot file (print to temp)
        await FileOpenService.OpenFileInEditorAsync(SelectedFile.DepotFile, isLocal: false);
    }

    protected override string GetItemPath(PendingFileViewModel item) => item.DepotFile;

    protected override string GetItemAction(PendingFileViewModel item) => item.Action;

    protected override string GetItemType(PendingFileViewModel item) => item.Type;
}
