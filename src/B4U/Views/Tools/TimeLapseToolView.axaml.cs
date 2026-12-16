using Avalonia;
using Avalonia.Controls;
using AvaloniaEdit;
using AvaloniaEdit.Rendering;
using B4U.Common;
using ReactiveUI.Avalonia;
using B4U.ViewModels.Tools;
using ReactiveUI;
using System;

namespace B4U.Views.Tools;

public partial class TimeLapseToolView : ReactiveUserControl<TimeLapseToolViewModel>
{
    private readonly TimeLapseAnnotationMargin _annotationMargin = new();
    private readonly TimeLapseLineBackgroundRenderer _lineBackgroundRenderer = new();

    public TimeLapseToolView()
    {
        InitializeComponent();

        if (Design.IsDesignMode)
        {
            return;
        }

        _annotationMargin.LineSelected += OnAnnotationLineSelected;
        TimeLapseEditorSurface.Editor.TextArea.LeftMargins.Insert(0, _annotationMargin);
        TimeLapseEditorSurface.Editor.TextArea.TextView.BackgroundRenderers.Add(_lineBackgroundRenderer);
        TimeLapseEditorSurface.Editor.TextArea.Caret.PositionChanged += OnCaretPositionChanged;

        this.WhenActivated(d =>
        {
            TimeLapseToolViewModel? viewModel = ViewModel;
            if (viewModel == null)
            {
                return;
            }

            d(viewModel.WhenAnyValue(vm => vm.EditorText, vm => vm.LanguageExtension)
                .Subscribe(_ => RenderCurrentContent(preserveViewport: true)));

            d(viewModel.WhenAnyValue(vm => vm.Lines, vm => vm.SelectedChange, vm => vm.ShowUserInformation, vm => vm.ShowAging)
                .Subscribe(_ => UpdateEditorDecorations()));

            d(viewModel.WhenAnyValue(vm => vm.AgingStartRgbColor, vm => vm.AgingEndRgbColor)
                .Subscribe(_ => UpdateEditorDecorations()));

            RenderCurrentContent(preserveViewport: true);
        });
    }

    private void RenderCurrentContent(bool preserveViewport)
    {
        if (ViewModel == null)
        {
            return;
        }

        TimeLapseEditorSurface.RenderText(ViewModel.EditorText, ViewModel.LanguageExtension, preserveViewport);
        UpdateEditorDecorations();
    }

    private void UpdateEditorDecorations()
    {
        if (ViewModel == null)
        {
            return;
        }

        _annotationMargin.UpdateLines(ViewModel.Lines, ViewModel.SelectedChange, ViewModel.ShowUserInformation, ViewModel.GetTooltipForLine);
        _lineBackgroundRenderer.Update(
            ViewModel.Lines,
            ViewModel.SelectedChange,
            ViewModel.ShowAging,
            ViewModel.AgingStartRgbColor,
            ViewModel.AgingEndRgbColor);
        TimeLapseEditorSurface.Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
    }

    private void OnAnnotationLineSelected(object? sender, int lineNumber)
    {
        SelectEditorLine(lineNumber);
    }

    private void OnCaretPositionChanged(object? sender, EventArgs e)
    {
        if (ViewModel == null)
        {
            return;
        }

        ViewModel.SelectLineNumber(TimeLapseEditorSurface.Editor.TextArea.Caret.Line);
    }

    private void SelectEditorLine(int lineNumber)
    {
        TextEditor editor = TimeLapseEditorSurface.Editor;
        if (editor.Document == null || ViewModel == null)
        {
            return;
        }

        int clampedLine = Math.Clamp(lineNumber, 1, editor.Document.LineCount);
        editor.TextArea.Caret.Position = new TextViewPosition(clampedLine, 1);
        editor.ScrollTo(clampedLine, 1);
        editor.TextArea.ClearSelection();
        var selectedLine = editor.Document.GetLineByNumber(clampedLine);
        editor.Select(selectedLine.Offset, selectedLine.Length);
        ViewModel.SelectLineNumber(clampedLine);
    }
}
