namespace B4U.Perforce.Records;

/// <summary>
/// Represents a Perforce user form specification.
/// </summary>
public sealed class UserSpecRecord
{
    public string User { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Type { get; set; } = "standard";
    public string AuthMethod { get; set; } = string.Empty;
}
