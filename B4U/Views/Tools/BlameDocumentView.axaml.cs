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

public partial class BlameDocumentView : ReactiveUserControl<BlameDocumentViewModel>
{
    private readonly RegistryOptions _sharedRegistryOpts = new(ThemeName.DarkPlus);
    private readonly BlameAnnotationMargin _annotationMargin = new();
    private Installation? _textMateInstallation;
    private BlameMinimapAdapter? _minimapAdapter;

    public BlameDocumentView()
    {
        InitializeComponent();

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
            d(viewModel.ToggleWordWrapInteraction.RegisterHandler(DoToggleWordWrap));
            d(viewModel.WhenAnyValue(vm => vm.BlameFile, vm => vm.SelectedChange)
                .Subscribe(_ => RenderCurrentBlame(preserveViewport: true)));
            d(Disposable.Create(() => _textMateInstallation?.SetGrammar("text.html.markdown")));

            RenderCurrentBlame(preserveViewport: true);
        });

        this.AddHandler(PointerWheelChangedEvent, (o, i) =>
        {
            if (i.KeyModifiers != KeyModifiers.Control || ViewModel == null)
            {
                return;
            }

            ViewModel.FontSize = i.Delta.Y > 0
                ? ViewModel.FontSize + 1
                : Math.Max(1, ViewModel.FontSize - 1);
            BlameTextEditor.FontSize = ViewModel.FontSize;
            i.Handled = true;
        }, RoutingStrategies.Tunnel, true);

        AttachedToVisualTree += (_, _) =>
        {
            _minimapAdapter ??= new BlameMinimapAdapter(BlameTextEditor, BlameMini);
            _minimapAdapter.UpdateLines(ViewModel?.BlameFile.Lines ?? []);
        };

        BlameTextEditor.Options.EnableHyperlinks = true;
        BlameTextEditor.Options.RequireControlModifierForHyperlinkClick = true;
        BlameTextEditor.FontFamily = new FontFamily("Consolas, 'Courier New', monospace");
        BlameTextEditor.TextArea.RightClickMovesCaret = true;

        _annotationMargin.ChangeClicked += OnAnnotationChangeClicked;
        _textMateInstallation = BlameTextEditor.InstallTextMate(_sharedRegistryOpts);
        _textMateInstallation.SetGrammar("text.html.markdown");
        BlameTextEditor.TextArea.LeftMargins.Insert(0, _annotationMargin);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _annotationMargin.ChangeClicked -= OnAnnotationChangeClicked;
        _minimapAdapter?.Dispose();
        _minimapAdapter = null;
    }

    private void DoBlameEditorUpdate(IInteractionContext<int, bool> interaction)
    {
        RenderCurrentBlame(interaction.Input, preserveViewport: false);
        interaction.SetOutput(true);
    }

    private void DoToggleWordWrap(IInteractionContext<bool, bool> interaction)
    {
        BlameTextEditor.WordWrap = interaction.Input;
        interaction.SetOutput(true);
    }

    private async void OnAnnotationChangeClicked(object? sender, string change)
    {
        if (ViewModel != null)
        {
            await ViewModel.OpenChangeAsync(change);
        }
    }

    private void OnPrevGroup(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => JumpGroup(-1);

    private void OnNextGroup(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => JumpGroup(+1);

    private void JumpGroup(int direction)
    {
        if (ViewModel == null || BlameTextEditor.Document == null || ViewModel.BlameFile.Lines.Count == 0)
        {
            return;
        }

        int caretLine = Math.Clamp(BlameTextEditor.TextArea.Caret.Line, 1, BlameTextEditor.Document.LineCount);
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

    private void NumericIntUpDown_ValueChanged(object? sender, Ursa.Controls.ValueChangedEventArgs<int> e)
    {
        if (ViewModel != null)
        {
            BlameTextEditor.FontSize = ViewModel.FontSize;
        }
    }

    private void RenderCurrentBlame(bool preserveViewport) => RenderCurrentBlame(null, preserveViewport);

    private void RenderCurrentBlame(int targetLine, bool preserveViewport) => RenderCurrentBlame((int?)targetLine, preserveViewport);

    private void RenderCurrentBlame(int? targetLine, bool preserveViewport)
    {
        if (ViewModel == null)
        {
            return;
        }

        string langScope = _sharedRegistryOpts.GetScopeByExtension(ViewModel.BlameFile.Extension) ?? "source.cpp";
        int existingCaretLine = BlameTextEditor.TextArea.Caret.Line;
        double existingVerticalOffset = BlameTextEditor.VerticalOffset;
        double existingHorizontalOffset = BlameTextEditor.HorizontalOffset;

        BlameTextEditor.Text = ViewModel.BlameFile.Text;
        BlameTextEditor.WordWrap = ViewModel.WordWrapEnabled;
        BlameTextEditor.FontSize = ViewModel.FontSize;
        _textMateInstallation?.SetGrammar(langScope);
        _annotationMargin.UpdateLines(ViewModel.BlameFile.Lines, ViewModel.SelectedChange, ViewModel.GetTooltipForLine);
        _minimapAdapter?.UpdateLines(ViewModel.BlameFile.Lines);

        if (targetLine.HasValue && BlameTextEditor.Document != null)
        {
            int requestedLine = targetLine.Value;
            if (requestedLine > 0)
            {
                SelectLine(Math.Clamp(requestedLine, 1, BlameTextEditor.Document.LineCount));
                return;
            }

            BlameTextEditor.TextArea.Caret.Position = new TextViewPosition(0, 1);
            BlameTextEditor.ScrollToHome();
            return;
        }

        if (!preserveViewport || BlameTextEditor.Document == null || BlameTextEditor.Document.LineCount == 0)
        {
            return;
        }

        int clampedCaretLine = Math.Clamp(existingCaretLine, 1, BlameTextEditor.Document.LineCount);
        BlameTextEditor.TextArea.Caret.Position = new TextViewPosition(clampedCaretLine, 1);
        BlameTextEditor.ScrollToVerticalOffset(existingVerticalOffset);
        BlameTextEditor.ScrollToHorizontalOffset(existingHorizontalOffset);
    }

    private void SelectLine(int lineNumber)
    {
        if (BlameTextEditor.Document == null || ViewModel == null)
        {
            return;
        }

        int clampedLine = Math.Clamp(lineNumber, 1, BlameTextEditor.Document.LineCount);
        BlameTextEditor.TextArea.Caret.Position = new TextViewPosition(clampedLine, 1);
        BlameTextEditor.ScrollTo(clampedLine, 1);
        BlameTextEditor.TextArea.ClearSelection();
        var selectedLine = BlameTextEditor.Document.GetLineByNumber(clampedLine);
        BlameTextEditor.Select(selectedLine.Offset, selectedLine.Length);
        if (clampedLine <= ViewModel.BlameFile.Lines.Count)
        {
            ViewModel.SelectChange(ViewModel.BlameFile.Lines[clampedLine - 1].Change);
        }
    }
}
