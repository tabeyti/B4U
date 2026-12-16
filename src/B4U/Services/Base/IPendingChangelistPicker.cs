using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Prompts the user to choose a pending changelist.
/// </summary>
public interface IPendingChangelistPicker
{
    /// <summary>
    /// Shows the pending changelist picker dialog.
    /// </summary>
    /// <param name="title">Dialog title.</param>
    /// <param name="confirmText">Confirmation button text.</param>
    /// <param name="preferredChangeId">Optional preferred changelist id.</param>
    /// <returns>The selected changelist id, or null if cancelled.</returns>
    Task<string?> PickAsync(string title, string confirmText, string? preferredChangeId = null);
}
