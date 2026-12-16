using Avalonia.Data.Converters;
using B4U.Models;
using System;
using System.Globalization;

namespace B4U.Converters;

/// <summary>
/// Static converters for BookmarkType enum values.
/// </summary>
public static class BookmarkTypeConverters
{
    /// <summary>
    /// Returns true if the bookmark type is File.
    /// </summary>
    public static readonly IValueConverter IsFile =
        new FuncValueConverter<BookmarkType, bool>(type => type == BookmarkType.File);

    /// <summary>
    /// Returns true if the bookmark type is Folder.
    /// </summary>
    public static readonly IValueConverter IsFolder =
        new FuncValueConverter<BookmarkType, bool>(type => type == BookmarkType.Folder);

    /// <summary>
    /// Returns true if the bookmark type is Changelist.
    /// </summary>
    public static readonly IValueConverter IsChangelist =
        new FuncValueConverter<BookmarkType, bool>(type => type == BookmarkType.Changelist);

    /// <summary>
    /// Returns true if the bookmark type is NOT Changelist (i.e., File or Folder).
    /// </summary>
    public static readonly IValueConverter IsNotChangelist =
        new FuncValueConverter<BookmarkType, bool>(type => type != BookmarkType.Changelist);
}
