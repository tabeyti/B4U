using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Provides clipboard operations for application layers that should not depend on UI controls.
/// </summary>
public interface IClipboardService
{
    /// <summary>
    /// Writes text to the system clipboard.
    /// </summary>
    /// <param name="text">The text payload to copy.</param>
    /// <returns>True when the text was copied; otherwise false.</returns>
    Task<bool> SetTextAsync(string text);
}
