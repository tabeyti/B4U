
using Avalonia.Data.Converters;

namespace B4U.Converters;

public static class FileTypeColorConverters
{
    public static readonly IValueConverter IsBinary =
        new FuncValueConverter<string?, bool>((value) => 
            null != value && value.ToLower().Contains("binary"));

    public static readonly IValueConverter IsText =
        new FuncValueConverter<string?, bool>((value) =>
            null != value && (value.ToLower().Contains("text") || value.ToLower().Contains("utf") || value.ToLower().Contains("unicode")));
    
    public static readonly IValueConverter IsEdit =
        new FuncValueConverter<string?, bool>((value) => 
            null != value && value.ToLower().Contains("edit"));
    
    public static readonly IValueConverter IsAdd =
        new FuncValueConverter<string?, bool>((value) => 
            null != value && value.ToLower().Contains("add"));
    
    public static readonly IValueConverter IsDelete =
        new FuncValueConverter<string?, bool>((value) => 
            null != value && value.ToLower().Contains("add"));
}