using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using AvaloniaEdit;
using AvaloniaEdit.Rendering;
using B4U.Common;
using B4U.ViewModels.Tools;
using ReactiveUI;
using ReactiveUI.Avalonia;
using System;
using System.Collections.Generic;

namespace B4U.Views.Tools;

public partial class BlameDocumentView : ReactiveUserControl<BlameDocumentViewModel>
{
    private readonly BlameAnnotationMargin _annotationMargin = new();
    private BlameMinimapAdapter? _minimapAdapter;

    public BlameDocumentView()
    {
        InitializeComponent();

        // Temporary code-behind toolbar commands; tracked under the code-behind remediation audit.
        BlameToolbar.PreviousCommand = ReactiveCommand.Create(() => JumpGroup(-1));
        BlameToolbar.NextCommand = ReactiveCommand.Create(() => JumpGroup(+1));

        if (Design.IsDesignMode)
        {
            return;
        }

        this.WhenActivated(d =>
        {
            BlameDocumentViewModel? viewModel = ViewModel;
            if (viewModel == null)
            {
                return;
            }

            d(viewModel.UpdateBlameEditorInteraction.RegisterHandler(DoBlameEditorUpdate));
            d(viewModel.WhenAnyValue(vm => vm.BlameFile, vm => vm.SelectedChange)
                .Subscribe(_ => RenderCurrentBlame(preserveViewport: true)));

            RenderCurrentBlame(preserveViewport: true);
        });

        _minimapAdapter = new BlameMinimapAdapter(BlameEditorSurface.Editor, BlameMini);
        BlameEditorSurface.TrackResource(_minimapAdapter);

        _annotationMargin.ChangeClicked += OnAnnotationChangeClicked;
        BlameEditorSurface.Editor.TextArea.LeftMargins.Insert(0, _annotationMargin);
    }

    private void DoBlameEditorUpdate(IInteractionContext<int, bool> interaction)
    {
        RenderCurrentBlame(interaction.Input, preserveViewport: false);
        interaction.SetOutput(true);
    }

    private async void OnAnnotationChangeClicked(object? sender, string change)
    {
        if (ViewModel != null)
        {
            await ViewModel.OpenChangeAsync(change);
        }
    }

    private void JumpGroup(int direction)
    {
        TextEditor editor = BlameEditorSurface.Editor;
        if (ViewModel == null || editor.Document == null || ViewModel.BlameFile.Lines.Count == 0)
        {
            return;
        }

        int caretLine = Math.Clamp(editor.TextArea.Caret.Line, 1, editor.Document.LineCount);
        List<int> runStarts = new(ViewModel.BlameFile.Lines.Count);
        string? previousChange = null;
        for (int i = 0; i < ViewModel.BlameFile.Lines.Count; i++)
        {
            string change = ViewModel.BlameFile.Lines[i].Change;
            if (!string.Equals(change, previousChange, StringComparison.Ordinal))
            {
                runStarts.Add(i + 1);
            }

            previousChange = change;
        }

        if (runStarts.Count == 0)
        {
            return;
        }

        int targetLine = direction > 0 ? runStarts[0] : runStarts[^1];
        if (direction > 0)
        {
            foreach (int runStart in runStarts)
            {
                if (runStart > caretLine)
                {
                    targetLine = runStart;
                    break;
                }
            }
        }
        else
        {
            for (int i = runStarts.Count - 1; i >= 0; i--)
            {
                if (runStarts[i] < caretLine)
                {
                    targetLine = runStarts[i];
                    break;
                }
            }
        }

        SelectLine(targetLine);
    }

    private void RenderCurrentBlame(bool preserveViewport) => RenderCurrentBlame(null, preserveViewport);

    private void RenderCurrentBlame(int targetLine, bool preserveViewport) => RenderCurrentBlame((int?)targetLine, preserveViewport);

    private void RenderCurrentBlame(int? targetLine, bool preserveViewport)
    {
        if (ViewModel == null)
        {
            return;
        }

        BlameEditorSurface.RenderText(ViewModel.BlameFile.Text, ViewModel.BlameFile.Extension, preserveViewport, targetLine);
        _annotationMargin.UpdateLines(ViewModel.BlameFile.Lines, ViewModel.SelectedChange, ViewModel.GetTooltipForLine);
        _minimapAdapter?.UpdateLines(ViewModel.BlameFile.Lines);
    }

    private void SelectLine(int lineNumber)
    {
        TextEditor editor = BlameEditorSurface.Editor;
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
        if (clampedLine <= ViewModel.BlameFile.Lines.Count)
        {
            ViewModel.SelectChange(ViewModel.BlameFile.Lines[clampedLine - 1].Change);
        }
    }
}
