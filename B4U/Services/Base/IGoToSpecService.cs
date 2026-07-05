using System.Threading.Tasks;
using B4U.Models;

namespace B4U.Services.Base;

/// <summary>
/// Opens Perforce specs from the Go To Spec dialog.
/// </summary>
public interface IGoToSpecService
{
    /// <summary>
    /// Opens the requested spec if it exists, otherwise notifies the user.
    /// </summary>
    Task GoToSpecAsync(GoToSpecTargetKind targetKind, string specName);
}
