using System.Threading;
using System.Threading.Tasks;
using B4U.Models.MergeCopy;

namespace B4U.Services.Base;

/// <summary>
/// Orchestrates merge/copy/integrate operation execution.
/// </summary>
public interface IMergeOperationService
{
    /// <summary>
    /// Executes a merge/copy/integrate operation.
    /// </summary>
    Task<MergeOperationResult> ExecuteAsync(
        MergeOperationRequest request,
        CancellationToken ct = default);

    /// <summary>
    /// Previews a merge/copy/integrate operation (dry run).
    /// </summary>
    Task<MergeOperationResult> PreviewAsync(
        MergeOperationRequest request,
        CancellationToken ct = default);
}
