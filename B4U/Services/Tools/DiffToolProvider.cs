using B4U.Services.Base;
using B4U.ViewModels.Tools;

namespace B4U.Services.Tools;

/// <summary>
/// Provides the primary diff tool without depending on the full dock factory.
/// </summary>
public sealed class DiffToolProvider : IDiffToolProvider
{
    private readonly DiffToolViewModel _diffToolViewModel;

    /// <summary>
    /// Initializes a new instance of the <see cref="DiffToolProvider"/> class.
    /// </summary>
    public DiffToolProvider(DiffToolViewModel diffToolViewModel)
    {
        _diffToolViewModel = diffToolViewModel;
    }

    /// <inheritdoc />
    public DiffToolViewModel GetDiffTool() => _diffToolViewModel;

    /// <inheritdoc />
    public void EnsureDiffToolVisible() => _diffToolViewModel.EnsureVisible();

    /// <inheritdoc />
    public DiffDocumentViewModel? GetPreviewDocument() => _diffToolViewModel.PreviewDocument;
}
