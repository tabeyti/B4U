namespace B4U.Core.Models;

/// <summary>
/// Supported built-in Perforce resolve strategies for the MVP workflow.
/// </summary>
public enum ResolveAction
{
    Safe,
    Auto,
    ForceMerge,
    AcceptYours,
    AcceptTheirs
}
