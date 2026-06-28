namespace B4U.Services.Base;

/// <summary>
/// Validates and persists signed offline access keys.
/// </summary>
public interface IAccessKeyService
{
    /// <summary>
    /// Returns true when the current user settings contain a valid access key.
    /// </summary>
    bool HasValidAccessKey();

    /// <summary>
    /// Validates and persists an access key.
    /// </summary>
    AccessKeyValidationResult AcceptAccessKey(string accessKey);
}
