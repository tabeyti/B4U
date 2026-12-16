using B4U.ViewModels.Tools;

namespace B4U.Services.Base;

/// <summary>
/// Provides access to the diff tool without requiring a full DockFactory dependency.
/// This interface breaks the circular dependency between DiffCoordinatorService and DockFactory.
/// </summary>
public interface IDiffToolProvider
{
    /// <summary>
    /// Gets the primary diff tool instance.
    /// </summary>
    DiffToolViewModel GetDiffTool();

    /// <summary>
    /// Ensures the diff tool is visible/active in the layout before interaction.
    /// </summary>
    void EnsureDiffToolVisible();

    /// <summary>
    /// Gets the live preview diff document, if one exists.
    /// </summary>
    DiffDocumentViewModel? GetPreviewDocument();
}
