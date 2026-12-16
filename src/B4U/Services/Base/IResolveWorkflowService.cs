using System.Collections.Generic;
using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Handles resolve tool launch orchestration.
/// </summary>
public interface IResolveWorkflowService
{
    /// <summary>
    /// Opens the resolve tool for one or more depot files.
    /// </summary>
    Task ShowResolveToolForFilesAsync(IReadOnlyList<string> depotFiles, string? changeId = null);

    /// <summary>
    /// Opens the resolve tool for one or more pending changelists.
    /// </summary>
    Task ShowResolveToolForChangesAsync(IReadOnlyList<string> changeIds);
}
