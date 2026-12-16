using System.Collections.Generic;

namespace B4U.Configuration;

/// <summary>
/// Settings for the external merge application.
/// </summary>
public class ExternalMergeSettings
{
    /// <summary>
    /// Whether to use P4Merge as the default merge application.
    /// When false, uses the custom application specified in <see cref="Application"/>.
    /// </summary>
    public bool UseP4Merge { get; set; } = true;

    /// <summary>
    /// Path to the external merge application executable.
    /// Only used when <see cref="UseP4Merge"/> is false.
    /// </summary>
    public string Application { get; set; } = string.Empty;

    /// <summary>
    /// Command-line arguments for the external merge application.
    /// Supports variable substitution:
    /// %b = Base file (common ancestor)
    /// %1 = "Theirs" file (file from the source of the integration)
    /// %2 = "Yours" file (file in the target of the integration)
    /// %r = Result file (where the merged result should be written)
    /// %n = Base file name only
    /// %m = Theirs file name only
    /// %y = Yours file name only
    /// %% = Literal % character
    /// </summary>
    public string Arguments { get; set; } = "%b %1 %2 %r";

    /// <summary>
    /// Per-extension merge application overrides.
    /// Key is the file extension (without leading dot, e.g., "cs", "txt").
    /// </summary>
    public List<ExtensionMergeOverride> ExtensionOverrides { get; set; } = [];

    /// <summary>
    /// Explicit path to the merge tool for interactive resolve sessions.
    /// This is used to set the P4MERGE environment variable when launching
    /// interactive resolve sessions via CLI.
    /// If not set, falls back to <see cref="Application"/> or auto-detected P4Merge.
    /// </summary>
    public string? P4MergeToolPath { get; set; }

    /// <summary>
    /// Creates a deep copy of this settings instance.
    /// </summary>
    public ExternalMergeSettings Clone()
    {
        var clone = new ExternalMergeSettings
        {
            UseP4Merge = UseP4Merge,
            Application = Application,
            Arguments = Arguments,
            ExtensionOverrides = [],
            P4MergeToolPath = P4MergeToolPath
        };

        foreach (var ov in ExtensionOverrides)
        {
            clone.ExtensionOverrides.Add(new ExtensionMergeOverride
            {
                Extension = ov.Extension,
                Application = ov.Application,
                Arguments = ov.Arguments,
                InFolder = ov.InFolder
            });
        }

        return clone;
    }
}

/// <summary>
/// Per-extension override for merge application settings.
/// </summary>
public class ExtensionMergeOverride
{
    /// <summary>
    /// File extension (without leading dot, e.g., "cs", "txt").
    /// </summary>
    public string Extension { get; set; } = string.Empty;

    /// <summary>
    /// Path to the merge application for this extension.
    /// </summary>
    public string Application { get; set; } = string.Empty;

    /// <summary>
    /// Arguments for the merge application.
    /// </summary>
    public string Arguments { get; set; } = "%b %1 %2 %r";

    /// <summary>
    /// Optional folder restriction. If set, this override only applies
    /// to files within this folder path.
    /// </summary>
    public string InFolder { get; set; } = string.Empty;
}
