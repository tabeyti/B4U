using TextMateSharp.Grammars;

namespace B4U.Controls.CodeEditor;

/// <summary>
/// Resolves a TextMate scope from a file extension with a safe fallback.
/// </summary>
public static class TextMateGrammarResolver
{
    public const string FallbackScope = "source.cpp";

    public static string ResolveScope(RegistryOptions registryOptions, string? extension)
    {
        string? scope = string.IsNullOrWhiteSpace(extension) ? null : registryOptions.GetScopeByExtension(extension);
        return string.IsNullOrWhiteSpace(scope) ? FallbackScope : scope;
    }
}
