using System;
using System.Reactive.Linq;
using Avalonia.Controls;
using LiveMarkdown.Avalonia;
using B4U.ViewModels.Tools;
using ReactiveUI;
using ReactiveUI.Avalonia;

namespace B4U.Views.Tools;

public partial class ChangeDetailsDocumentView : ReactiveUserControl<ChangeDetailsViewModel>
{
    private GridLength? _lastDetailsHeight;
    private bool _isDetailsVisible;

    public ChangeDetailsDocumentView()
    {
        InitializeComponent();

        this.WhenActivated(d =>
        {
            ObservableStringBuilder markdownBuilder = new();
            MarkdownRenderer.MarkdownBuilder = markdownBuilder;

            d(this.WhenAnyValue(x => x.ViewModel!.Description)
                .ObserveOn(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(description =>
                {
                    markdownBuilder.Clear();
                    markdownBuilder.Append(description);
                }));

            d(this.WhenAnyValue(x => x.ViewModel!.IsDetailsSectionVisible)
                .ObserveOn(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(UpdateDetailsRow));
        });
    }

    private void UpdateDetailsRow(bool isVisible)
    {
        RowDefinition row = DetailsRoot.RowDefinitions[1];
        if (isVisible)
        {
            if (!_isDetailsVisible)
            {
                row.Height = _lastDetailsHeight ?? new GridLength(1, GridUnitType.Star);
            }

            row.MinHeight = 96;
            _isDetailsVisible = true;
            return;
        }

        if (_isDetailsVisible && row.Height.Value > 0)
        {
            _lastDetailsHeight = row.Height;
        }

        row.MinHeight = 0;
        row.Height = new GridLength(0);
        _isDetailsVisible = false;
    }
}
