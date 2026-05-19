using System.Threading.Tasks;

namespace B4U.Services.Base;

/// <summary>
/// Opens B4U documentation targets.
/// </summary>
public interface IDocumentationService
{
    /// <summary>
    /// Opens a documentation target using the operating system shell.
    /// </summary>
    Task OpenAsync(string target);
}

