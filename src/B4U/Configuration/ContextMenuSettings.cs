using System;
using System.Collections.Generic;
using System.Linq;

namespace B4U.Configuration;

public sealed class ContextMenuSettings
{
    public string Profile { get; set; } = "Recommended";

    public Dictionary<string, ContextMenuContextSettings> Contexts { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public ContextMenuSettings Clone()
    {
        ContextMenuSettings clone = new()
        {
            Profile = Profile
        };

        foreach (KeyValuePair<string, ContextMenuContextSettings> kvp in Contexts)
        {
            clone.Contexts[kvp.Key] = kvp.Value.Clone();
        }

        return clone;
    }
}

public sealed class ContextMenuContextSettings
{
    public List<string> HiddenCommandIds { get; set; } = [];

    public List<string> OrderedCommandIds { get; set; } = [];

    public ContextMenuContextSettings Clone()
    {
        return new ContextMenuContextSettings
        {
            HiddenCommandIds = HiddenCommandIds.ToList(),
            OrderedCommandIds = OrderedCommandIds.ToList()
        };
    }
}
