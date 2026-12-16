using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using AvaloniaEdit.Document;
using AvaloniaEdit.TextMate;
using Avalonia.VisualTree;
using B4U.Diagnostics.Core.Models;
using B4U.Diagnostics.ViewModels;
using TextMateSharp.Grammars;
using System.Reflection;
using static AvaloniaEdit.TextMate.TextMate;

namespace B4U.Diagnostics;

public sealed partial class MainWindow : Window
{
    private const int NoCommonSuffix = 0;

    private readonly MainWindowViewModel _viewModel;
    private readonly RegistryOptions _registryOptions = new(ThemeName.DarkPlus);
    private readonly TextDocument _selectedLogDocument = new();
    private readonly SelectedLogLineMargin _selectedLogLineMargin = new();
    private TextMate.Installation? _textMateInstallation;
    private bool _isSyncingLogSelection;

    public MainWindow()
    {
        InitializeComponent();
        ConfigureSelectedLogEditor();
        _viewModel = new MainWindowViewModel();
        DataContext = _viewModel;
        UpdateSelectedLogDocument(_viewModel.SelectedLogText);
        _selectedLogLineMargin.SetSelectedLineNumber(_viewModel.SelectedLogDocumentLine);
        _viewModel.CopyTextRequested += OnCopyTextRequested;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        LogTreeDataGrid.RowSelection!.SelectionChanged += OnLogSelectionChanged;
        Closed += OnClosed;
    }

    private async void OnCopyTextRequested(object? sender, string text)
    {
        IClipboard? clipboard = Clipboard;
        if (clipboard is not null)
        {
            await clipboard.SetTextAsync(text);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.SelectedLogText)
            && _selectedLogDocument.Text != _viewModel.SelectedLogText)
        {
            UpdateSelectedLogDocument(_viewModel.SelectedLogText);
        }

        if (e.PropertyName == nameof(MainWindowViewModel.SelectedLogDocumentLine))
        {
            _selectedLogLineMargin.SetSelectedLineNumber(_viewModel.SelectedLogDocumentLine);
        }

        if ((e.PropertyName == nameof(MainWindowViewModel.SelectedLogEntry)
                || e.PropertyName == nameof(MainWindowViewModel.SelectedLogScrollRequest))
            && _viewModel.SelectedLogEntry is not null)
        {
            Dispatcher.UIThread.Post(
                async () => await SyncLogSelectionAndScrollAsync(),
                DispatcherPriority.Background);
        }

        if (e.PropertyName == nameof(MainWindowViewModel.TelemetryScrollRequest)
            && _viewModel.TelemetryRows.Count > 0)
        {
            Dispatcher.UIThread.Post(
                () => TelemetryRowsListBox.ScrollIntoView(_viewModel.TelemetryRows[^1]),
                DispatcherPriority.Background);
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        Closed -= OnClosed;
        _viewModel.CopyTextRequested -= OnCopyTextRequested;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        if (LogTreeDataGrid.RowSelection is not null)
        {
            LogTreeDataGrid.RowSelection.SelectionChanged -= OnLogSelectionChanged;
        }
        _textMateInstallation?.Dispose();
        _textMateInstallation = null;
        _viewModel.Dispose();
        DataContext = null;
    }

    private void OnLogSelectionChanged(object? sender, EventArgs e)
    {
        if (_isSyncingLogSelection)
        {
            return;
        }

        object? selectedItem = sender?.GetType().GetProperty("SelectedItem", BindingFlags.Public | BindingFlags.Instance)
            ?.GetValue(sender);
        if (selectedItem is DiagnosticLogEntry selectedLogEntry)
        {
            _viewModel.SelectedLogEntry = selectedLogEntry;
        }
    }

    private void ConfigureSelectedLogEditor()
    {
        SelectedLogEditor.Options.EnableHyperlinks = true;
        SelectedLogEditor.Options.RequireControlModifierForHyperlinkClick = true;
        SelectedLogEditor.TextArea.RightClickMovesCaret = true;
        SelectedLogEditor.Document = _selectedLogDocument;
        SelectedLogEditor.TextArea.LeftMargins.Insert(0, _selectedLogLineMargin);

        _textMateInstallation = SelectedLogEditor.InstallTextMate(_registryOptions);
        string? logScope = _registryOptions.GetScopeByExtension(".log");
        _textMateInstallation.SetGrammar(string.IsNullOrWhiteSpace(logScope) ? "source.log" : logScope);
    }

    private void UpdateSelectedLogDocument(string text)
    {
        string normalizedText = text ?? string.Empty;
        string currentText = _selectedLogDocument.Text;
        if (currentText == normalizedText)
        {
            return;
        }

        using (_selectedLogDocument.RunUpdate())
        {
            ApplyMinimalDocumentChange(currentText, normalizedText);
        }

        _selectedLogDocument.UndoStack.ClearAll();
    }

    private void ApplyMinimalDocumentChange(string currentText, string nextText)
    {
        int commonPrefixLength = GetCommonPrefixLength(currentText, nextText);
        int commonSuffixLength = GetCommonSuffixLength(
            currentText,
            nextText,
            commonPrefixLength);
        int removeLength = currentText.Length - commonPrefixLength - commonSuffixLength;
        string insertText = nextText.Substring(
            commonPrefixLength,
            nextText.Length - commonPrefixLength - commonSuffixLength);

        if (removeLength == 0)
        {
            _selectedLogDocument.Insert(commonPrefixLength, insertText);
            return;
        }

        _selectedLogDocument.Replace(commonPrefixLength, removeLength, insertText);
    }

    private async Task SyncLogSelectionAndScrollAsync()
    {
        if (_viewModel.SelectedLogEntry is null || LogTreeDataGrid.RowSelection is null)
        {
            return;
        }

        int modelIndex = _viewModel.LogEntries.IndexOf(_viewModel.SelectedLogEntry);
        if (modelIndex < 0)
        {
            return;
        }

        IndexPath modelPath = new(modelIndex);
        int rowIndex = GetLogRowIndex(modelPath, modelIndex);
        if (rowIndex < 0)
        {
            return;
        }

        try
        {
            _isSyncingLogSelection = true;
            InvokeRowSelectionMethod("Clear");
            InvokeRowSelectionMethod("Select", modelPath);
        }
        finally
        {
            _isSyncingLogSelection = false;
        }

        if (LogTreeDataGrid.TryGetRow(rowIndex) is { } realizedRow)
        {
            realizedRow.BringIntoView();
            return;
        }

        double estimatedRowHeight = GetEstimatedLogRowHeight();
        if (estimatedRowHeight <= 0)
        {
            estimatedRowHeight = 24;
        }

        TryScrollToLogRow(rowIndex, estimatedRowHeight);

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (LogTreeDataGrid.TryGetRow(rowIndex) is { } row)
            {
                row.BringIntoView();
            }
        }, DispatcherPriority.Background);
    }

    private int GetLogRowIndex(IndexPath modelPath, int fallbackIndex)
    {
        object? source = LogTreeDataGrid.GetType().GetProperty("Source", BindingFlags.Public | BindingFlags.Instance)
            ?.GetValue(LogTreeDataGrid);
        object? rows = source?.GetType().GetProperty("Rows", BindingFlags.Public | BindingFlags.Instance)
            ?.GetValue(source);
        MethodInfo? modelIndexToRowIndex = rows?.GetType().GetMethod(
            "ModelIndexToRowIndex",
            BindingFlags.Public | BindingFlags.Instance,
            binder: null,
            types: [typeof(IndexPath)],
            modifiers: null);

        if (modelIndexToRowIndex?.Invoke(rows, [modelPath]) is int rowIndex)
        {
            return rowIndex;
        }

        return fallbackIndex;
    }

    private void InvokeRowSelectionMethod(string methodName, params object[]? arguments)
    {
        object? rowSelection = LogTreeDataGrid.RowSelection;
        if (rowSelection is null)
        {
            return;
        }

        MethodInfo? method = rowSelection.GetType().GetMethod(
            methodName,
            BindingFlags.Public | BindingFlags.Instance,
            binder: null,
            types: arguments?.Select(argument => argument.GetType()).ToArray() ?? Type.EmptyTypes,
            modifiers: null);

        method?.Invoke(rowSelection, arguments);
    }

    private void TryScrollToLogRow(int rowIndex, double estimatedRowHeight)
    {
        object? scrollViewer = LogTreeDataGrid.GetType().GetProperty("Scroll", BindingFlags.Public | BindingFlags.Instance)
            ?.GetValue(LogTreeDataGrid);

        if (scrollViewer == null)
        {
            return;
        }

        PropertyInfo? offsetProperty = scrollViewer.GetType().GetProperty("Offset", BindingFlags.Public | BindingFlags.Instance);
        if (offsetProperty == null || !offsetProperty.CanWrite)
        {
            return;
        }

        object? currentOffset = offsetProperty.GetValue(scrollViewer);
        if (currentOffset is null)
        {
            return;
        }

        PropertyInfo? yProperty = currentOffset.GetType().GetProperty("Y", BindingFlags.Public | BindingFlags.Instance);
        if (yProperty == null || !yProperty.CanRead)
        {
            return;
        }

        double currentY = (double)(yProperty.GetValue(currentOffset) ?? 0d);
        double targetY = Math.Max(0d, (rowIndex * estimatedRowHeight) - estimatedRowHeight);
        if (Math.Abs(targetY - currentY) < 0.5d)
        {
            return;
        }

        object? targetOffset = currentOffset.GetType().GetMethod(
            "WithY",
            BindingFlags.Public | BindingFlags.Instance,
            binder: null,
            types: [typeof(double)],
            modifiers: null)
            ?.Invoke(currentOffset, [targetY]);

        if (targetOffset is not null)
        {
            offsetProperty.SetValue(scrollViewer, targetOffset);
        }
    }

    private double GetEstimatedLogRowHeight()
    {
        foreach (object visual in LogTreeDataGrid.GetVisualDescendants())
        {
            if (!string.Equals(visual.GetType().Name, "TreeDataGridRow", StringComparison.Ordinal))
            {
                continue;
            }

            PropertyInfo? boundsProperty = visual.GetType().GetProperty("Bounds", BindingFlags.Public | BindingFlags.Instance);
            object? bounds = boundsProperty?.GetValue(visual);
            PropertyInfo? heightProperty = bounds?.GetType().GetProperty("Height", BindingFlags.Public | BindingFlags.Instance);
            if (heightProperty is not null
                && heightProperty.GetValue(bounds) is double height
                && height > 0)
            {
                return height;
            }
        }

        return 24;
    }

    private static int GetCommonPrefixLength(string left, string right)
    {
        int length = Math.Min(left.Length, right.Length);
        int index = 0;
        while (index < length && left[index] == right[index])
        {
            index++;
        }

        return index;
    }

    private static int GetCommonSuffixLength(string left, string right, int commonPrefixLength)
    {
        int leftIndex = left.Length - 1;
        int rightIndex = right.Length - 1;
        int suffixLength = NoCommonSuffix;
        while (leftIndex >= commonPrefixLength
               && rightIndex >= commonPrefixLength
               && left[leftIndex] == right[rightIndex])
        {
            suffixLength++;
            leftIndex--;
            rightIndex--;
        }

        return suffixLength;
    }
}
