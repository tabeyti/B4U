using System.Collections.Generic;
using System.Text.Json;

namespace B4U.Configuration;

/// <summary>
/// Stores opt-in persisted UI preferences for a single tool.
/// </summary>
public sealed class ToolPreferenceSet
{
    /// <summary>
    /// Gets or sets whether preferences for the owning tool are restored and saved.
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// Gets or sets the persisted preference values keyed by stable preference name.
    /// </summary>
    public Dictionary<string, JsonElement> Values { get; set; } = new();

    /// <summary>
    /// Creates a deep copy of this preference set.
    /// </summary>
    public ToolPreferenceSet Clone()
    {
        var clone = new ToolPreferenceSet
        {
            IsEnabled = IsEnabled
        };

        foreach ((string key, JsonElement value) in Values)
        {
            clone.Values[key] = value.Clone();
        }

        return clone;
    }
}
