using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.TextMate;
using B4U.Common;
using B4U.ViewModels.Tools;
using ReactiveUI;
using ReactiveUI.Avalonia;
using System;
using System.Collections.Generic;
using System.Reactive.Disposables;
using TextMateSharp.Grammars;
using static AvaloniaEdit.TextMate.TextMate;

namespace B4U.Views.Tools;

public partial class DiffDocumentView : ReactiveUserControl<DiffDocumentViewModel>
{
    private readonly RegistryOptions _sharedRegistryOpts = new(ThemeName.DarkPlus);

    private Installation? _textMateInstallation;
    private DiffLineNumberMargin _diffLineNumberMargin = new();
    private DiffMinimapAdapter? _minimapAdapter;

    public DiffDocumentView()
    {
        InitializeComponent();

        if (Design.IsDesignMode)
        {
            return;
        }

        this.WhenActivated(d =>
        {
            DiffDocumentViewModel? viewModel = ViewModel;
            if (viewModel == null)
            {
                return;
            }

            d(viewModel.UpdateDiffEditorsInteraction.RegisterHandler(DoDiffEditorsUpdate));
            d(viewModel.ToggleWordWrapInteraction.RegisterHandler(DoToggleWordWrap));
            d(viewModel.WhenAnyValue(vm => vm.FileDiff)
                .Subscribe(_ => RenderCurrentDiff(preserveViewport: true)));
            d(Disposable.Create(() => _textMateInstallation?.SetGrammar("text.html.markdown")));

            RenderCurrentDiff(preserveViewport: true);
        });

        this.AddHandler(PointerWheelChangedEvent, (o, i) =>
        {
            if (i.KeyModifiers != KeyModifiers.Control)
            {
                return;
            }

            if (i.Delta.Y > 0)
            {
                ViewModel!.FontSize++;
            }
            else
            {
                ViewModel!.FontSize = ViewModel!.FontSize > 1 ? ViewModel!.FontSize - 1 : 1;
            }

            i.Handled = true;
        }, RoutingStrategies.Tunnel, true);

        AttachedToVisualTree += (_, _) =>
        {
            _minimapAdapter ??= new DiffMinimapAdapter(DiffTextEditor, DiffMini);
        };

        DiffTextEditor.Options.EnableHyperlinks = true;
        DiffTextEditor.Options.RequireControlModifierForHyperlinkClick = true;
        DiffTextEditor.FontFamily = new FontFamily("Consolas, 'Courier New', monospace");
        DiffTextEditor.TextArea.RightClickMovesCaret = true;

        _textMateInstallation = DiffTextEditor.InstallTextMate(_sharedRegistryOpts);
        _textMateInstallation.SetGrammar("text.html.markdown");
        DiffTextEditor.TextArea.TextView.ElementGenerators.Insert(0, new DiffMarkerHiderElementGenerator());
        DiffTextEditor.TextArea.TextView.BackgroundRenderers.Add(new DiffLineBackgroundRenderer());
        DiffTextEditor.TextArea.TextView.ElementGenerators.Add(new DiffHeaderElementGenerator());
        DiffTextEditor.TextArea.LeftMargins.Insert(0, _diffLineNumberMargin);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _minimapAdapter?.Dispose();
        _minimapAdapter = null;
    }

    private void DoDiffEditorsUpdate(IInteractionContext<int, bool> interaction)
    {
        RenderCurrentDiff(interaction.Input, preserveViewport: false);

        interaction.SetOutput(true);
    }

    private void DoToggleWordWrap(IInteractionContext<bool, bool> interaction)
    {
        DiffTextEditor.WordWrap = interaction.Input;
        interaction.SetOutput(true);
    }

    private void OnPrevChangeSet(object? s, RoutedEventArgs e) => Jump(-1);

    private void OnNextChangeSet(object? s, RoutedEventArgs e) => Jump(+1);

    private void Jump(int direction)
    {
        if (string.IsNullOrWhiteSpace(DiffTextEditor.Text))
        {
            return;
        }

        TextEditor editor = DiffTextEditor;
        var doc = editor.Document;
        if (doc == null || doc.LineCount == 0)
        {
            return;
        }

        int caretLine = Math.Clamp(editor.TextArea.Caret.Line, 1, doc.LineCount);
        List<int> runStarts = new(doc.LineCount);
        char previousMarker = '\0';

        for (int line = 1; line <= doc.LineCount; line++)
        {
            if (!TryGetMarker(line, out char marker))
            {
                previousMarker = '\0';
                continue;
            }

            if (marker != previousMarker)
            {
                runStarts.Add(line);
            }

            previousMarker = marker;
        }

        if (runStarts.Count == 0)
        {
            return;
        }

        int targetLine;
        if (direction > 0)
        {
            targetLine = runStarts[0];
            for (int i = 0; i < runStarts.Count; i++)
            {
                if (runStarts[i] > caretLine)
                {
                    targetLine = runStarts[i];
                    break;
                }
            }
        }
        else
        {
            targetLine = runStarts[runStarts.Count - 1];
            for (int i = runStarts.Count - 1; i >= 0; i--)
            {
                if (runStarts[i] < caretLine)
                {
                    targetLine = runStarts[i];
                    break;
                }
            }
        }

        DiffTextEditor.TextArea.Caret.Position = new TextViewPosition(targetLine, 1);
        DiffTextEditor.ScrollTo(targetLine, 1);
        DiffTextEditor.TextArea.ClearSelection();

        var selectedLine = doc.GetLineByNumber(targetLine);
        editor.Select(selectedLine.Offset, selectedLine.Length);

        bool TryGetMarker(int lineNumber, out char marker)
        {
            marker = '\0';
            if (lineNumber < 1 || lineNumber > doc.LineCount)
            {
                return false;
            }

            var line = doc.GetLineByNumber(lineNumber);
            if (line.Length <= 0)
            {
                return false;
            }

            char c = doc.GetCharAt(line.Offset);
            if (c is '+' or '-')
            {
                marker = c;
                return true;
            }

            return false;
        }
    }

    private async void OnRevertSelectionClick(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }

        var doc = DiffTextEditor.Document;
        if (doc is null)
        {
            return;
        }

        var selection = DiffTextEditor.TextArea.Selection;
        int startLine;
        int endLine;

        if (selection == null || selection.IsEmpty)
        {
            startLine = endLine = DiffTextEditor.TextArea.Caret.Line;
        }
        else
        {
            var startPosition = selection.StartPosition;
            var endPosition = selection.EndPosition;
            startLine = Math.Min(startPosition.Line, endPosition.Line);
            endLine = Math.Max(startPosition.Line, endPosition.Line);
        }

        await ViewModel.RunRevertSelectionAsync(startLine, endLine);
    }

    private void NumericIntUpDown_ValueChanged(object? sender, Ursa.Controls.ValueChangedEventArgs<int> e)
    {
        if (ViewModel != null)
        {
            DiffTextEditor.FontSize = ViewModel.FontSize;
        }
    }

    private void RenderCurrentDiff(bool preserveViewport)
    {
        RenderCurrentDiff(targetLine: null, preserveViewport);
    }

    private void RenderCurrentDiff(int targetLine, bool preserveViewport)
    {
        RenderCurrentDiff((int?)targetLine, preserveViewport);
    }

    private void RenderCurrentDiff(int? targetLine, bool preserveViewport)
    {
        if (ViewModel == null)
        {
            return;
        }

        string langScope = _sharedRegistryOpts.GetScopeByExtension(ViewModel.FileDiff.Extension) ?? "source.cpp";
        string diffText = ViewModel.FileDiff.IsDiff2
            ? ViewModel.FileDiff.Text
            : ViewModel.FileDiff.TextWithoutFileHeaders;

        int existingCaretLine = DiffTextEditor.TextArea.Caret.Line;
        double existingVerticalOffset = DiffTextEditor.VerticalOffset;
        double existingHorizontalOffset = DiffTextEditor.HorizontalOffset;

        DiffTextEditor.Text = diffText;
        DiffTextEditor.WordWrap = ViewModel.WordWrapEnabled;
        _diffLineNumberMargin.UpdateMapping(diffText);
        _textMateInstallation?.SetGrammar(langScope);

        if (targetLine.HasValue && DiffTextEditor.Document != null)
        {
            int requestedLine = targetLine.Value;
            if (requestedLine > 0)
            {
                int clampedLine = Math.Clamp(requestedLine, 1, DiffTextEditor.Document.LineCount);
                DiffTextEditor.TextArea.Caret.Position = new TextViewPosition(clampedLine, 1);
                DiffTextEditor.ScrollTo(clampedLine, 1);
                return;
            }

            DiffTextEditor.TextArea.Caret.Position = new TextViewPosition(0, 1);
            DiffTextEditor.ScrollToHome();
            return;
        }

        if (!preserveViewport || DiffTextEditor.Document == null || DiffTextEditor.Document.LineCount == 0)
        {
            return;
        }

        int clampedCaretLine = Math.Clamp(existingCaretLine, 1, DiffTextEditor.Document.LineCount);
        DiffTextEditor.TextArea.Caret.Position = new TextViewPosition(clampedCaretLine, 1);
        DiffTextEditor.ScrollToVerticalOffset(existingVerticalOffset);
        DiffTextEditor.ScrollToHorizontalOffset(existingHorizontalOffset);
    }
}
