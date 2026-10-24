using System;
using System.Reactive.Linq;
using Avalonia.Controls;
using B4U.ViewModels.Tools;
using ReactiveUI;
using ReactiveUI.Avalonia;

namespace B4U.Views.Tools;

public partial class ChangeDetailsDocumentView : ReactiveUserControl<ChangeDetailsViewModel>
{
    private const int DetailsBodyRowIndex = 1;
    private const int FilesSectionRowIndex = 3;

    private GridLength? _lastDetailsHeight;
    private bool _isDetailsVisible;

    public ChangeDetailsDocumentView()
    {
        InitializeComponent();

        this.WhenActivated(d =>
        {
            d(this.WhenAnyValue(x => x.ViewModel!.IsDetailsPanelVisible)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(UpdateDetailsRow));

            d(this.WhenAnyValue(x => x.ViewModel!.FilesSectionRowHeight)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(UpdateFilesRowHeight));

            d(this.WhenAnyValue(x => x.ViewModel!.FilesSectionMinHeight)
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(UpdateFilesRowMinHeight));
        });
    }

    private void UpdateDetailsRow(bool isVisible)
    {
        RowDefinition row = DetailsRoot.RowDefinitions[DetailsBodyRowIndex];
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

    private void UpdateFilesRowHeight(string? rowHeight)
    {
        DetailsRoot.RowDefinitions[FilesSectionRowIndex].Height = string.Equals(rowHeight, "Auto", StringComparison.OrdinalIgnoreCase)
            ? GridLength.Auto
            : new GridLength(1, GridUnitType.Star);
    }

    private void UpdateFilesRowMinHeight(double minHeight)
    {
        DetailsRoot.RowDefinitions[FilesSectionRowIndex].MinHeight = minHeight;
    }
}
