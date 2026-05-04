using System;
using System.Reactive.Linq;
using LiveMarkdown.Avalonia;
using B4U.ViewModels.Tools;
using ReactiveUI;
using ReactiveUI.Avalonia;

namespace B4U.Views.Tools;

public partial class ChangeDetailsDocumentView : ReactiveUserControl<ChangeDetailsViewModel>
{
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
        });
    }
}
