using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace B4U.Extensions;

public static class ControlExtensions
{
    public static T? FindRecursive<T>(this Visual? control, string name)  where T : Visual
    {
        if (control == null) return null;

        // Check if this control is a ScrollViewer
        if (control is T findItem && findItem.Name == name)
            return findItem;

        // Recursively search children
        foreach (var child in control.GetVisualChildren())
        {
            var result = FindRecursive<T>(child, name);
            if (result != null)
                return result;
        }

        return null;
    }
}
