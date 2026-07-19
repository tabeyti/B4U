using System;
using System.Text;

namespace B4U.Common;

/// <summary>
/// Builds clipboard text that matches the diff editor's visible content by omitting
/// unified-diff marker characters hidden by <see cref="DiffMarkerHiderElementGenerator"/>.
/// </summary>
public static class DiffDisplayTextBuilder
{
    /// <summary>
    /// Returns the selected document range without hidden markers at included line starts.
    /// </summary>
    public static string Build(string documentText, int selectionStart, int selectionLength)
    {
        ArgumentNullException.ThrowIfNull(documentText);
        ArgumentOutOfRangeException.ThrowIfNegative(selectionStart);
        ArgumentOutOfRangeException.ThrowIfNegative(selectionLength);

        int selectionEnd = checked(selectionStart + selectionLength);
        if (selectionEnd > documentText.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(selectionLength));
        }

        var builder = new StringBuilder(selectionLength);
        for (int offset = selectionStart; offset < selectionEnd; offset++)
        {
            char character = documentText[offset];
            bool isLineStart = offset == 0 || documentText[offset - 1] == '\n';
            if (isLineStart && IsHiddenMarker(character))
            {
                continue;
            }

            builder.Append(character);
        }

        return builder.ToString();
    }

    private static bool IsHiddenMarker(char character) => character is '+' or '-' or ' ';
}
