using System;
using Avalonia.Data.Converters;
using B4U.ViewModels.Tools.Pending;

namespace B4U.Converters;

/// <summary>
/// Converters used to assign style classes for pending changelist rows.
/// </summary>
public static class PendingChangeClassConverters
{
    public static readonly IValueConverter IsDefault =
        new FuncValueConverter<ChangelistBrowserEntry?, bool>(value =>
            value is not null && string.Equals(
                value.Changelist.Change,
                PendingChangeViewModel.DefaultChangeId,
                StringComparison.OrdinalIgnoreCase));

    public static readonly IValueConverter IsNonDefault =
        new FuncValueConverter<ChangelistBrowserEntry?, bool>(value =>
            value is not null && !string.Equals(
                value.Changelist.Change,
                PendingChangeViewModel.DefaultChangeId,
                StringComparison.OrdinalIgnoreCase));
}
