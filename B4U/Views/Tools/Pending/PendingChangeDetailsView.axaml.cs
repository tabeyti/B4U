using AvaloniaEdit.TextMate;
using LiveMarkdown.Avalonia;
using Avalonia.Controls;
using B4U.ViewModels.Tools.Pending;
using ReactiveUI;
using ReactiveUI.Avalonia;
using System;
using System.Reactive.Linq;
using TextMateSharp.Grammars;

namespace B4U.Views.Tools.Pending;

public partial class PendingChangeDetailsView : ReactiveUserControl<PendingChangeDetailsViewModel>
{
    private const int DetailsBodyRowIndex = 1;
    private const int FilesSectionRowIndex = 3;
    private const int OpenedFilesRowIndex = 0;
    private const int ShelvedFilesRowIndex = 2;

    private readonly RegistryOptions _registryOptions = new(ThemeName.DarkPlus);
    private TextMate.Installation? _textMateInstallation;
    private ObservableStringBuilder? _markdownBuilder;
    private GridLength? _lastDescriptionPanelHeight;
    private bool _isDescriptionPanelVisible;

    public PendingChangeDetailsView()
    {
        InitializeComponent();

        this.WhenActivated(d =>
        {
            // Setup TextMate for markdown syntax highlighting
            _textMateInstallation = DescriptionEditor.InstallTextMate(_registryOptions);
            _textMateInstallation.SetGrammar("source.gfm"); // GitHub Flavored Markdown

            // Setup LiveMarkdown preview for both display and edit preview modes
            _markdownBuilder = new ObservableStringBuilder();
            DescriptionPreview.MarkdownBuilder = _markdownBuilder;
            EditPreview.MarkdownBuilder = _markdownBuilder;

            // Sync editor text with ViewModel.EditableDescription (two-way)
            // When ViewModel changes, update editor
            d(this.WhenAnyValue(x => x.ViewModel!.EditableDescription)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(description =>
                {
                    if (DescriptionEditor.Text != description)
                    {
                        DescriptionEditor.Text = description ?? string.Empty;
                    }
                    // Update markdown preview
                    _markdownBuilder?.Clear();
                    _markdownBuilder?.Append(description ?? string.Empty);
                }));

            // When editor changes, update ViewModel
            d(Observable.FromEventPattern(
                    h => DescriptionEditor.TextChanged += h,
                    h => DescriptionEditor.TextChanged -= h)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(_ =>
                {
                    if (ViewModel != null && ViewModel.EditableDescription != DescriptionEditor.Text)
                    {
                        ViewModel.EditableDescription = DescriptionEditor.Text;
                    }
                    // Update markdown preview on each change
                    _markdownBuilder?.Clear();
                    _markdownBuilder?.Append(DescriptionEditor.Text ?? string.Empty);
                }));

            d(this.WhenAnyValue(x => x.ViewModel!.DetailsSectionRowHeight)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(UpdateDescriptionPanelRow));

            d(this.WhenAnyValue(x => x.ViewModel!.OpenedFilesSectionRowHeight)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(height => UpdateFileSectionRow(OpenedFilesRowIndex, height, ViewModel?.OpenedFilesSectionMinHeight ?? 0)));

            d(this.WhenAnyValue(x => x.ViewModel!.OpenedFilesSectionMinHeight)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(minHeight => UpdateFileSectionRow(OpenedFilesRowIndex, ViewModel?.OpenedFilesSectionRowHeight, minHeight)));

            d(this.WhenAnyValue(x => x.ViewModel!.ShelvedFilesSectionRowHeight)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(height => UpdateFileSectionRow(ShelvedFilesRowIndex, height, ViewModel?.ShelvedFilesSectionMinHeight ?? 0)));

            d(this.WhenAnyValue(x => x.ViewModel!.ShelvedFilesSectionMinHeight)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(minHeight => UpdateFileSectionRow(ShelvedFilesRowIndex, ViewModel?.ShelvedFilesSectionRowHeight, minHeight)));

            d(this.WhenAnyValue(x => x.ViewModel!.FilesSectionRowHeight)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(UpdateFilesPanelRowHeight));

            d(this.WhenAnyValue(x => x.ViewModel!.FilesSectionMinHeight)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(UpdateFilesPanelMinHeight));
        });
    }

    private void UpdateDescriptionPanelRow(string? rowHeight)
    {
        bool isVisible = !string.Equals(rowHeight, "Auto", StringComparison.OrdinalIgnoreCase);
        RowDefinition row = DetailsRoot.RowDefinitions[DetailsBodyRowIndex];
        if (isVisible)
        {
            if (!_isDescriptionPanelVisible)
            {
                row.Height = _lastDescriptionPanelHeight ?? new GridLength(1, GridUnitType.Star);
            }

            row.MinHeight = 96;
            _isDescriptionPanelVisible = true;
            return;
        }

        if (_isDescriptionPanelVisible && row.Height.Value > 0)
        {
            _lastDescriptionPanelHeight = row.Height;
        }

        row.MinHeight = 0;
        row.Height = new GridLength(0);
        _isDescriptionPanelVisible = false;
    }

    private void UpdateFileSectionRow(int rowIndex, string? rowHeight, double minHeight)
    {
        RowDefinition row = FilesRoot.RowDefinitions[rowIndex];
        bool isCollapsed = string.Equals(rowHeight, "Auto", StringComparison.OrdinalIgnoreCase);

        row.MinHeight = isCollapsed ? 0 : minHeight;
        row.Height = isCollapsed
            ? GridLength.Auto
            : new GridLength(1, GridUnitType.Star);
    }

    private void UpdateFilesPanelMinHeight(double minHeight)
    {
        DetailsRoot.RowDefinitions[FilesSectionRowIndex].MinHeight = minHeight;
    }

    private void UpdateFilesPanelRowHeight(string? rowHeight)
    {
        DetailsRoot.RowDefinitions[FilesSectionRowIndex].Height = string.Equals(rowHeight, "Auto", StringComparison.OrdinalIgnoreCase)
            ? GridLength.Auto
            : new GridLength(1, GridUnitType.Star);
    }
}
