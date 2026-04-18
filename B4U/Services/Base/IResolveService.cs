using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using B4U.Core.Models;
using B4U.Models;

namespace B4U.Services.Base;

/// <summary>
/// Loads and applies resolve operations for one or more files.
/// </summary>
public interface IResolveService
{
    /// <summary>
    /// Loads a resolve session for the specified files.
    /// </summary>
    Task<ResolveSession> LoadSessionAsync(ResolveLaunchRequest request, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Loads all unresolved files in the current workspace.
    /// </summary>
    Task<ResolveSession> LoadAllUnresolvedAsync(CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Applies a resolve action to the specified items.
    /// </summary>
    Task<ResolveApplyResult> ApplyAsync(
        IReadOnlyList<ResolveItem> items,
        ResolveAction action,
        string? changeId = null,
        CancellationToken cancellationToken = default);
}
