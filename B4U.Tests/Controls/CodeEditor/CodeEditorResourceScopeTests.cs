using B4U.Controls.CodeEditor;

namespace B4U.Tests.Controls.CodeEditor;

public sealed class CodeEditorResourceScopeTests
{
    [Fact]
    public void Dispose_DisposesRegisteredResources()
    {
        CodeEditorResourceScope scope = new();
        TrackingDisposable resource = new();

        scope.Add(resource);
        scope.Dispose();

        Assert.True(resource.IsDisposed);
    }

    [Fact]
    public void Add_DisposesImmediately_AfterScopeWasDisposed()
    {
        CodeEditorResourceScope scope = new();
        scope.Dispose();

        TrackingDisposable resource = new();
        scope.Add(resource);

        Assert.True(resource.IsDisposed);
    }

    private sealed class TrackingDisposable : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose()
        {
            IsDisposed = true;
        }
    }
}
