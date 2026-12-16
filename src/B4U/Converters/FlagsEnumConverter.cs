using Avalonia.Data.Converters;
using System;
using System.Globalization;

namespace B4U.Converters;

/// <summary>
/// Converter for binding checkboxes to individual flags in a flags enum.
/// Usage: IsChecked="{Binding EnumProperty, Converter={StaticResource FlagsEnumConverter}, ConverterParameter={x:Static ns:MyEnum.Flag}}"
/// </summary>
public class FlagsEnumConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value == null || parameter == null)
        {
            return false;
        }

        int currentValue = System.Convert.ToInt32(value);
        int flagValue = System.Convert.ToInt32(parameter);

        return (currentValue & flagValue) == flagValue;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value == null || parameter == null)
        {
            return null;
        }

        // This converter requires the binding to be TwoWay and we need to handle the toggle.
        // Since we can't access the original value in ConvertBack, we use a workaround
        // by returning BindingOperations.DoNothing and handling the toggle in the ViewModel
        // However, for simplicity, we'll use a different approach with a multi-binding or behavior
        
        // For now, return the flag value if checked, 0 if unchecked
        // The actual toggling logic needs to be handled differently
        bool isChecked = (bool)value;
        int flagValue = System.Convert.ToInt32(parameter);

        return isChecked ? flagValue : 0;
    }
}
