using System;
using System.Globalization;
using Avalonia.Data.Converters;
using B4U.ViewModels.Tools;

namespace B4U.Converters;

public static class EnumConverters
{
    public static readonly IValueConverter IsChangelistMode =
        new FuncValueConverter<HistoryViewMode, bool>(mode => mode == HistoryViewMode.Changelist);

    public static readonly IValueConverter IsFileHistoryMode =
        new FuncValueConverter<HistoryViewMode, bool>(mode => mode == HistoryViewMode.FileHistory);
}
