using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using AvaloniaEdit.TextMate;
using B4U.Diagnostics.ViewModels;
using TextMateSharp.Grammars;
using static AvaloniaEdit.TextMate.TextMate;

namespace B4U.Diagnostics;

public sealed partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly RegistryOptions _registryOptions = new(ThemeName.DarkPlus);
    private TextMate.Installation? _textMateInstallation;

    public MainWindow()
    {
        InitializeComponent();
        ConfigureSelectedLogEditor();
        _viewModel = new MainWindowViewModel();
        DataContext = _viewModel;
        SelectedLogEditor.Text = _viewModel.SelectedLogText;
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
            && SelectedLogEditor.Text != _viewModel.SelectedLogText)
        {
            SelectedLogEditor.Text = _viewModel.SelectedLogText;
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

        _textMateInstallation = SelectedLogEditor.InstallTextMate(_registryOptions);
        string? logScope = _registryOptions.GetScopeByExtension(".log");
        _textMateInstallation.SetGrammar(string.IsNullOrWhiteSpace(logScope) ? "source.log" : logScope);
    }
}
