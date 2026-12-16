using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Avalonia.Data.Converters;
using Avalonia.Media;
using B4U.Perforce.Records;
using B4U.ViewModels.Tools.Pending;

namespace B4U.Converters;

public sealed record FileActionIconStyleInfo(string Icon, ISolidColorBrush Brush);


public static class DescribeFileConverters
{
    public static readonly IValueConverter ToActionIconInfo = 
        new FuncValueConverter<DescribeFile?, FileActionIconStyleInfo?>(value =>
            null != value && value is DescribeFile vm ? FileActionIconRegistry.Resolve(vm.Action) : null);
}

public static class PendingFileConverters
{
    public static readonly IValueConverter ToActionIconInfo =
        new FuncValueConverter<object?, FileActionIconStyleInfo?>(value =>
            null != value && value is PendingFileViewModel vm ? FileActionIconRegistry.Resolve(vm.Action) :
                value is string action ? FileActionIconRegistry.Resolve(action) : null);

    /// <summary>
    /// Converts a depot path to either full path or filename only based on a boolean parameter.
    /// Usage: MultiBinding with [0]=DepotFile, [1]=ShowFileNameOnly
    /// </summary>
    public static readonly IMultiValueConverter ToDisplayPath = new DisplayPathConverter();

    private class DisplayPathConverter : IMultiValueConverter
    {
        public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
        {
            if (values.Count < 2 || values[0] is not string depotFile)
                return values.Count > 0 ? values[0] : string.Empty;

            bool showFileNameOnly = values[1] is bool b && b;
            return showFileNameOnly ? Path.GetFileName(depotFile) : depotFile;
        }
    }
}

/// <summary>
/// Registry for file action icons and their associated colors
/// </summary>
public static class FileActionIconRegistry
{
    private static readonly Dictionary<string, FileActionIconStyleInfo> _map = new(StringComparer.OrdinalIgnoreCase);
    private static bool _isInitialized = false;

    /// <summary>
    /// Register an icon and color for a specific key
    /// </summary>
    public static void Register(string key, string icon, Color color) =>
        _map[key] = new FileActionIconStyleInfo(icon, new SolidColorBrush(color));

    /// <summary>
    /// Register an icon and brush for a specific key
    /// </summary>
    public static void Register(string key, string icon, SolidColorBrush brush) =>
        _map[key] = new FileActionIconStyleInfo(icon, brush);

    /// <summary>
    /// Resolve the icon info for an action
    /// </summary>
    public static FileActionIconStyleInfo Resolve(string action)
    {
        if (!_isInitialized)
        {
            InitializeDefaults();
        }

        _map.TryGetValue(action.Replace("/", "").ToLower(), out var info);

        return info ?? _map["default"];
    }

    /// <summary>
    /// Initialize the default icon mappings
    /// </summary>
    private static void InitializeDefaults()
    {
        if (_isInitialized) return;

        Register("default", "mdi-select-all", Colors.Yellow);
        Register("add", "mdi-plus", Colors.Green);
        Register("edit", "mdi-pencil", Colors.CornflowerBlue);
        Register("delete", "mdi-minus", Colors.IndianRed);
        Register("branch", "mdi-source-branch", Colors.Green);
        Register("moveadd", "mdi-file-move", Colors.Orange);
        Register("movedelete", "mdi-file-move-outline", Colors.IndianRed);
        Register("integrate", "mdi-merge", Colors.CornflowerBlue);
        Register("import", "mdi-import", Colors.Teal);
        Register("purge", "mdi-delete-forever-outline", Colors.IndianRed);
        Register("Archive", "mdi-archive", Colors.Teal);

        _isInitialized = true;
    }
}