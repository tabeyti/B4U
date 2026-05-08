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
    private readonly RegistryOptions _registryOptions = new(ThemeName.DarkPlus);
    private TextMate.Installation? _textMateInstallation;
    private ObservableStringBuilder? _markdownBuilder;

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
                .ObserveOn(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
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
                .Throttle(TimeSpan.FromMilliseconds(100))
                .ObserveOn(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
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

            d(this.WhenAnyValue(x => x.ViewModel!.OpenedFilesSectionRowHeight)
                .ObserveOn(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(height => DetailsRoot.RowDefinitions[3].Height = ToGridLength(height)));

            d(this.WhenAnyValue(x => x.ViewModel!.ShelvedFilesSectionRowHeight)
                .ObserveOn(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(height => DetailsRoot.RowDefinitions[5].Height = ToGridLength(height)));
        });
    }

    private static GridLength ToGridLength(string? value)
    {
        return string.Equals(value, "Auto", StringComparison.OrdinalIgnoreCase)
            ? GridLength.Auto
            : new GridLength(1, GridUnitType.Star);
    }
}
