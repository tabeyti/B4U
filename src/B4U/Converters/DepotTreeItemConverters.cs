using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using B4U.Common;
using B4U.Services;
using B4U.ViewModels.Tools;

namespace B4U.Converters;

/// <summary>
/// Represents information for UI display of a depot tree item
/// </summary>
public sealed record DepotTreeItemIconStyleInfo(string Icon, ISolidColorBrush Brush);
public sealed record DepotTreeItemTextInfo(string Text, ISolidColorBrush Brush);

/// <summary>
/// Static instance of the DepotItemToIconInfoConverter for use in XAML
/// </summary>
public static class DepotTreeItemConverters
{
    /// <summary>
    /// Converts a NavTreeItemViewModel to an IconInfo object
    /// </summary>
    public static readonly IValueConverter ToIconInfo = 
        new FuncValueConverter<NavTreeItemViewModel?, DepotTreeItemIconStyleInfo?>(value =>
            null != value && value is NavTreeItemViewModel vm ? DepotTreeIconRegistry.Resolve(vm) : null);    
}


/// <summary>
/// Registry for file and directory icons and their associated colors
/// </summary>
public static class DepotTreeIconRegistry
{
    private static readonly Dictionary<string, DepotTreeItemIconStyleInfo> _map = new(StringComparer.OrdinalIgnoreCase);
    private static bool _isInitialized = false;

    /// <summary>
    /// Register an icon and color for a specific key
    /// </summary>
    public static void Register(string key, string icon, Color color) =>
        _map[key] = new DepotTreeItemIconStyleInfo(icon, new SolidColorBrush(color));

    /// <summary>
    /// Register an icon and brush for a specific key
    /// </summary>
    public static void Register(string key, string icon, SolidColorBrush brush) =>
        _map[key] = new DepotTreeItemIconStyleInfo(icon, brush);

    /// <summary>
    /// Resolve the icon info for a depot tree item
    /// </summary>
    public static DepotTreeItemIconStyleInfo Resolve(NavTreeItemViewModel vm)
    {
        if (!_isInitialized)
        {
            InitializeDefaults();
        }

        if (vm == null)
        {
            return _map["default"];
        }
        
        if (vm.IsRoot)
        {
            return _map[vm.IsStreamDepot ? "depot:stream" : "depot"];
        }

        if (vm.IsDirectory)
        {
            if (vm.IsStreamDepot && IsTopLevelStreamsFolder(vm))
            {
                return _map["dir:stream"];
            }
            return _map[vm.IsExpanded ? "dir:open" : "dir:closed"];
        }        

        string ext = Path.GetExtension(vm.Name).ToLowerInvariant();
        return _map.TryGetValue(ext, out var info) ? info : _map["default"];
    }

    /// <summary>
    /// Initialize the default icon mappings
    /// </summary>
    private static void InitializeDefaults()
    {
        if (_isInitialized) return;

        Register("depot", ThemeResourceResolver.ResolveIcon(AppIconKeys.NavModeDepot), Colors.Plum);
        Register("depot:stream", ThemeResourceResolver.ResolveIcon(AppIconKeys.NavModeDepotStream), Colors.Plum);
        
        // Default file icon
        Register("default", "mdi-file-document", Colors.Gray);

        // Directory icons
        Register("dir:closed", "mdi-folder", Colors.CornflowerBlue);
        Register("dir:open", "mdi-folder-open", Colors.CornflowerBlue);
        Register("dir:stream", ThemeResourceResolver.ResolveIcon(AppIconKeys.NavFolderStream), Colors.CornflowerBlue);

        // Code files
        Register(".cs", "mdi-language-csharp", Colors.MediumPurple);
        Register(".cpp", "mdi-language-cpp", Colors.SteelBlue);
        Register(".c", "mdi-language-c", Colors.SteelBlue);
        Register(".h", "mdi-language-cpp", Colors.LightSteelBlue);
        Register(".hpp", "mdi-language-cpp", Colors.LightSteelBlue);
        Register(".js", "mdi-language-javascript", Colors.Gold);
        Register(".ts", "mdi-language-typescript", Colors.DodgerBlue);
        Register(".py", "mdi-language-python", Colors.DarkGreen);
        Register(".java", "mdi-language-java", Colors.Chocolate);
        Register(".html", "mdi-language-html5", Colors.OrangeRed);
        Register(".css", "mdi-language-css3", Colors.DodgerBlue);
        Register(".xml", "mdi-xml", Colors.DarkOrange);
        Register(".json", "mdi-code-json", Colors.LightSeaGreen);
        Register(".csproj", "mdi-microsoft-visual-studio", Colors.MediumPurple);

        // Document files
        Register(".doc", "mdi-file-word", Colors.Goldenrod);
        Register(".docx", "mdi-file-word", Colors.Goldenrod);
        Register(".pdf", "mdi-file-pdf", Colors.Crimson);
        Register(".txt", "mdi-file-document", Colors.DimGray);
        Register(".md", "mdi-language-markdown", Colors.SlateGray);

        // Spreadsheet files
        Register(".xls", "mdi-file-excel", Colors.ForestGreen);
        Register(".xlsx", "mdi-file-excel", Colors.ForestGreen);
        Register(".csv", "mdi-file-delimited", Colors.DarkGreen);

        // Presentation files
        Register(".ppt", "mdi-file-powerpoint", Colors.Tomato);
        Register(".pptx", "mdi-file-powerpoint", Colors.Tomato);

        // Image files
        Register(".jpg", "mdi-file-image", Colors.Orchid);
        Register(".jpeg", "mdi-file-image", Colors.Orchid);
        Register(".png", "mdi-file-image", Colors.Orchid);
        Register(".gif", "mdi-file-image", Colors.Orchid);
        Register(".svg", "mdi-file-image", Colors.Orchid);
        Register(".bmp", "mdi-file-image", Colors.Orchid);

        // Archive files
        Register(".zip", "mdi-zip-box", Colors.Sienna);
        Register(".rar", "mdi-zip-box", Colors.Sienna);
        Register(".7z", "mdi-zip-box", Colors.Sienna);
        Register(".tar", "mdi-zip-box", Colors.Sienna);
        Register(".gz", "mdi-zip-box", Colors.Sienna);

        // Executable files
        Register(".exe", "mdi-application", Colors.DarkSlateBlue);
        Register(".dll", "mdi-cog", Colors.SlateBlue);

        Register(".uasset", "mdi-unreal", Colors.White);
        Register(".map", "mdi-unreal", Colors.White);

        // Perforce specific files
        Register(".p4ignore", "mdi-source-branch", Colors.DarkCyan);

        _isInitialized = true;
    }

    private static bool IsTopLevelStreamsFolder(NavTreeItemViewModel vm)
    {
        if (!string.Equals(vm.Name, "streams", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string trimmed = vm.Path.Trim('/');
        string[] segments = trimmed.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length == 2;
    }
}
