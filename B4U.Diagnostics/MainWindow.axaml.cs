using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using AvaloniaEdit.Document;
using AvaloniaEdit.TextMate;
using B4U.Diagnostics.ViewModels;
using TextMateSharp.Grammars;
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
        Closed += OnClosed;
        Loaded += (_, _) =>
        {
            if (_viewModel.SelectedLogEntry is not null)
            {
                LogEntriesListBox.ScrollIntoView(_viewModel.SelectedLogEntry);
            }
        };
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
                () => LogEntriesListBox.ScrollIntoView(_viewModel.SelectedLogEntry),
                DispatcherPriority.Background);
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        Closed -= OnClosed;
        _viewModel.CopyTextRequested -= OnCopyTextRequested;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _textMateInstallation?.Dispose();
        _textMateInstallation = null;
        _viewModel.Dispose();
        DataContext = null;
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
