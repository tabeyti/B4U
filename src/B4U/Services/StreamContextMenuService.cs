using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.Services.ContextMenus;
using B4U.ViewModels.Tools.Streams;

namespace B4U.Services;

/// <summary>
/// Builds composed stream context menus from stream tool selection state.
/// </summary>
public sealed class StreamContextMenuService : IStreamContextMenuService
{
    private readonly IContextMenuComposer _composer;
    private readonly StreamContextMenuBuilder _builder = new();

    public StreamContextMenuService(IContextMenuComposer composer)
    {
        _composer = composer;
    }

    /// <inheritdoc />
    public MenuFlyout BuildFor(object? contextDataContext, IReadOnlyList<object> selectedItems)
    {
        MenuFlyout flyout = new()
        {
            Placement = PlacementMode.Pointer
        };

        if (contextDataContext is StreamsToolViewModel streamsViewModel)
        {
            StreamRecord? selectedStream = ResolveSelectedStream(streamsViewModel, selectedItems);
            _builder.Build(flyout, streamsViewModel, selectedStream);
        }

        if (flyout.Items.Count == 0)
        {
            flyout.Items.Add(new MenuItem
            {
                Header = "No actions available",
                IsEnabled = false
            });
        }

        _composer.Apply(flyout, contextDataContext, selectedItems);
        return flyout;
    }

    private static StreamRecord? ResolveSelectedStream(
        StreamsToolViewModel streamsViewModel,
        IReadOnlyList<object> selectedItems)
    {
        return selectedItems.OfType<StreamRecord>().FirstOrDefault()
            ?? selectedItems.OfType<StreamTreeItemViewModel>().Select(item => item.Record).FirstOrDefault()
            ?? selectedItems.OfType<StreamGraphNodeViewModel>().Select(node => node.Stream).FirstOrDefault()
            ?? streamsViewModel.SelectedStream;
    }
}
