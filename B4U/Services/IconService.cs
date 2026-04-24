using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace B4U.Services;

/// <summary>
/// Service for accessing available Material Design icons from the Projektanker.Icons.Avalonia.MaterialDesign package.
/// </summary>
public class IconService
{
    private static readonly Lazy<IReadOnlyList<string>> _availableIcons = new(LoadAvailableIcons);

    /// <summary>
    /// Gets all available Material Design icon keys (e.g., "mdi-account", "mdi-home").
    /// </summary>
    public static IReadOnlyList<string> AvailableIcons => _availableIcons.Value;

    private static IReadOnlyList<string> LoadAvailableIcons()
    {
        var icons = new List<string>();

        try
        {
            // Get the MaterialDesignIconProvider assembly
            var assembly = Assembly.Load("Projektanker.Icons.Avalonia.MaterialDesign");
            var resourceNames = assembly.GetManifestResourceNames();

            // Resource names are in format: Projektanker.Icons.Avalonia.MaterialDesign.Assets.{icon-name}.svg
            const string prefix = "Projektanker.Icons.Avalonia.MaterialDesign.Assets.";
            const string suffix = ".svg";

            foreach (var resourceName in resourceNames)
            {
                if (resourceName.StartsWith(prefix) && resourceName.EndsWith(suffix))
                {
                    // Extract icon name and convert to mdi-{name} format
                    var iconName = resourceName
                        .Substring(prefix.Length, resourceName.Length - prefix.Length - suffix.Length);
                    icons.Add($"mdi-{iconName}");
                }
            }

            icons.Sort(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception)
        {
            // Fallback to a minimal set if we can't load from assembly
            icons.AddRange(new[]
            {
                "mdi-view-dashboard",
                "mdi-view-grid",
                "mdi-view-list",
                "mdi-folder",
                "mdi-file",
                "mdi-cog",
                "mdi-home"
            });
        }

        return icons;
    }

    /// <summary>
    /// Searches for icons matching the given query.
    /// </summary>
    /// <param name="query">Search query (case-insensitive)</param>
    /// <returns>Matching icon keys</returns>
    public static IEnumerable<string> SearchIcons(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return AvailableIcons;
        }

        var searchTerms = query.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return AvailableIcons
            .Where(icon =>
            {
                var iconLower = icon.ToLowerInvariant();
                return searchTerms.All(term => iconLower.Contains(term));
            });
    }
}
