namespace B4U.Configuration;

/// <summary>
/// Settings for the external diff application.
/// </summary>
public class ExternalDiffSettings
{
    /// <summary>
    /// Whether to use an external diff application instead of the built-in diff viewer.
    /// </summary>
    public bool UseExternalDiff { get; set; } = false;

    /// <summary>
    /// Path to the external diff application executable.
    /// </summary>
    public string Application { get; set; } = string.Empty;

    /// <summary>
    /// Command-line arguments for the external diff application.
    /// Supports variable substitution:
    /// %1 = Left file (base/older version)
    /// %2 = Right file (newer version)
    /// %n = Left file name only
    /// %m = Right file name only
    /// %t = Left file title/label
    /// %T = Right file title/label
    /// </summary>
    public string Arguments { get; set; } = "%1 %2";

    /// <summary>
    /// Creates a deep copy of this settings instance.
    /// </summary>
    public ExternalDiffSettings Clone()
    {
        return new ExternalDiffSettings
        {
            UseExternalDiff = UseExternalDiff,
            Application = Application,
            Arguments = Arguments
        };
    }
}
