using AvaloniaEdit;

namespace B4U.Controls.CodeEditor;

/// <summary>
/// Installs and removes editor-specific decorations such as margins, renderers, and element generators.
/// </summary>
public interface ICodeEditorDecorationInstaller
{
    /// <summary>
    /// Installs the decoration on the editor.
    /// </summary>
    void Install(TextEditor editor);

    /// <summary>
    /// Removes the decoration from the editor.
    /// </summary>
    void Uninstall(TextEditor editor);
}
