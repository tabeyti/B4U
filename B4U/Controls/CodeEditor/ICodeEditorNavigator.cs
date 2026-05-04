namespace B4U.Controls.CodeEditor;

/// <summary>
/// Moves a code editor between tool-specific logical targets.
/// </summary>
public interface ICodeEditorNavigator
{
    /// <summary>
    /// Moves to the previous logical target if one exists.
    /// </summary>
    bool TryMovePrevious();

    /// <summary>
    /// Moves to the next logical target if one exists.
    /// </summary>
    bool TryMoveNext();
}
