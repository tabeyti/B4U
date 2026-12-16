using System;
using System.Collections.Generic;

namespace B4U.Controls.CodeEditor;

/// <summary>
/// Tracks disposable editor-scoped resources and releases them when the host control detaches.
/// </summary>
public sealed class CodeEditorResourceScope : IDisposable
{
    private readonly List<IDisposable> _resources = [];
    private bool _isDisposed;

    public void Add(IDisposable resource)
    {
        if (_isDisposed)
        {
            resource.Dispose();
            return;
        }

        _resources.Add(resource);
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        for (int i = 0; i < _resources.Count; i++)
        {
            _resources[i].Dispose();
        }

        _resources.Clear();
    }
}
