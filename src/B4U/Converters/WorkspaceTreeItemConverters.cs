using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Data.Converters;
using Avalonia.Media;
using B4U.ViewModels.Tools;

namespace B4U.Converters;

/// <summary>
/// Represents information for UI display of a workspace tree item.
/// </summary>
public sealed record WorkspaceTreeItemIconStyleInfo(string Icon, ISolidColorBrush Brush);

/// <summary>
/// Static converters for WorkspacesTreeItemViewModel.
/// </summary>
public static class WorkspaceTreeItemConverters
{
    /// <summary>
    /// Converts a WorkspacesTreeItemViewModel to an IconInfo object.
    /// </summary>
    public static readonly IValueConverter ToIconInfo =
        new FuncValueConverter<WorkspacesTreeItemViewModel?, WorkspaceTreeItemIconStyleInfo?>(value =>
            value is WorkspacesTreeItemViewModel vm ? WorkspaceTreeIconRegistry.Resolve(vm) : null);
}

/// <summary>
/// Registry for workspace file and directory icons and their associated colors.
/// </summary>
public static class WorkspaceTreeIconRegistry
{
    private static readonly Dictionary<string, WorkspaceTreeItemIconStyleInfo> _map = new(StringComparer.OrdinalIgnoreCase);
    private static bool _isInitialized;

    /// <summary>
    /// Register an icon and color for a specific key.
    /// </summary>
    public static void Register(string key, string icon, Color color) =>
        _map[key] = new WorkspaceTreeItemIconStyleInfo(icon, new SolidColorBrush(color));

    /// <summary>
    /// Register an icon and brush for a specific key.
    /// </summary>
    public static void Register(string key, string icon, SolidColorBrush brush) =>
        _map[key] = new WorkspaceTreeItemIconStyleInfo(icon, brush);

    /// <summary>
    /// Resolve the icon info for a workspace tree item.
    /// </summary>
    public static WorkspaceTreeItemIconStyleInfo Resolve(WorkspacesTreeItemViewModel vm)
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
            return _map["workspace"];
        }

        if (vm.IsDirectory)
        {
            return _map[vm.IsExpanded ? "dir:open" : "dir:closed"];
        }

        string ext = Path.GetExtension(vm.Name).ToLowerInvariant();
        return _map.TryGetValue(ext, out var info) ? info : _map["default"];
    }

    /// <summary>
    /// Initialize the default icon mappings.
    /// </summary>
    private static void InitializeDefaults()
    {
        if (_isInitialized) return;

        Register("workspace", "mdi-folder-account", Colors.MediumSeaGreen);

        // Default file icon
        Register("default", "mdi-file-document", Colors.Gray);

        // Directory icons
        Register("dir:closed", "mdi-folder", Colors.MediumSeaGreen);
        Register("dir:open", "mdi-folder-open", Colors.MediumSeaGreen);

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

        // Unreal Engine files
        Register(".uasset", "mdi-unreal", Colors.White);
        Register(".umap", "mdi-unreal", Colors.White);

        // Perforce specific files
        Register(".p4ignore", "mdi-source-branch", Colors.DarkCyan);

        _isInitialized = true;
    }
}
