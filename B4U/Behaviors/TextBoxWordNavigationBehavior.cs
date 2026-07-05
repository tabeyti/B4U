using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Xaml.Interactivity;
using System;

namespace B4U.Behaviors;

/// <summary>
/// Adds word-wise caret movement to a <see cref="TextBox"/> for Ctrl/Alt plus Left/Right,
/// and preserves the expected selection extension when Shift is held.
/// </summary>
public sealed class TextBoxWordNavigationBehavior : Behavior<TextBox>
{
    /// <inheritdoc />
    protected override void OnAttached()
    {
        base.OnAttached();

        if (AssociatedObject is null)
        {
            return;
        }

        AssociatedObject.KeyDown += OnKeyDown;
    }

    /// <inheritdoc />
    protected override void OnDetaching()
    {
        if (AssociatedObject is not null)
        {
            AssociatedObject.KeyDown -= OnKeyDown;
        }

        base.OnDetaching();
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (AssociatedObject is null || !IsWordNavigationGesture(e.KeyModifiers, e.Key))
        {
            return;
        }

        string text = AssociatedObject.Text ?? string.Empty;
        int caretIndex = Clamp(AssociatedObject.CaretIndex, 0, text.Length);
        int targetIndex = e.Key == Key.Left
            ? GetPreviousWordBoundary(text, caretIndex)
            : GetNextWordBoundary(text, caretIndex);

        if ((e.KeyModifiers & KeyModifiers.Shift) != 0)
        {
            int anchorIndex = GetSelectionAnchor(
                AssociatedObject.SelectionStart,
                AssociatedObject.SelectionEnd,
                AssociatedObject.CaretIndex,
                text.Length);
            AssociatedObject.SelectionStart = Math.Min(anchorIndex, targetIndex);
            AssociatedObject.SelectionEnd = Math.Max(anchorIndex, targetIndex);
            AssociatedObject.CaretIndex = targetIndex;
        }
        else
        {
            AssociatedObject.CaretIndex = targetIndex;
            AssociatedObject.ClearSelection();
        }

        e.Handled = true;
    }

    internal static bool IsWordNavigationGesture(KeyModifiers modifiers, Key key)
    {
        if (key is not (Key.Left or Key.Right))
        {
            return false;
        }

        return (modifiers & (KeyModifiers.Control | KeyModifiers.Alt)) != 0;
    }

    internal static int GetPreviousWordBoundary(string text, int caretIndex)
    {
        if (caretIndex <= 0)
        {
            return 0;
        }

        int index = Clamp(caretIndex, 0, text.Length) - 1;

        while (index >= 0 && !IsWordChar(text[index]))
        {
            index--;
        }

        while (index >= 0 && IsWordChar(text[index]))
        {
            index--;
        }

        return index + 1;
    }

    internal static int GetNextWordBoundary(string text, int caretIndex)
    {
        if (caretIndex >= text.Length)
        {
            return text.Length;
        }

        int index = Clamp(caretIndex, 0, text.Length);

        if (IsWordChar(text[index]))
        {
            while (index < text.Length && IsWordChar(text[index]))
            {
                index++;
            }

            return index;
        }

        while (index < text.Length && !IsWordChar(text[index]))
        {
            index++;
        }

        return index;
    }

    internal static int GetSelectionAnchor(int selectionStart, int selectionEnd, int caretIndex, int textLength)
    {
        int clampedCaretIndex = Clamp(caretIndex, 0, textLength);

        if (selectionStart == selectionEnd)
        {
            return clampedCaretIndex;
        }

        if (clampedCaretIndex == selectionEnd)
        {
            return selectionStart;
        }

        if (clampedCaretIndex == selectionStart)
        {
            return selectionEnd;
        }

        return clampedCaretIndex;
    }

    private static bool IsWordChar(char value)
    {
        return char.IsLetterOrDigit(value) || value == '_';
    }

    private static int Clamp(int value, int min, int max)
    {
        if (value < min)
        {
            return min;
        }

        if (value > max)
        {
            return max;
        }

        return value;
    }
}
