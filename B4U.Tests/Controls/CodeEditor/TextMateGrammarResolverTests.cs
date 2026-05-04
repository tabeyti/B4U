using B4U.Controls.CodeEditor;
using TextMateSharp.Grammars;

namespace B4U.Tests.Controls.CodeEditor;

public sealed class TextMateGrammarResolverTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("does-not-exist")]
    public void ResolveScope_FallsBackToCpp_WhenExtensionCannotBeResolved(string? extension)
    {
        RegistryOptions registryOptions = new(ThemeName.DarkPlus);

        string scope = TextMateGrammarResolver.ResolveScope(registryOptions, extension);

        Assert.Equal(TextMateGrammarResolver.FallbackScope, scope);
    }
}
