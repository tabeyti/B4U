using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using System.Windows.Input;
using B4U.UI.Controls;

namespace B4U.UI.Playground;

/// <summary>
/// Supplies state and commands for the customizable-toolbar laboratory.
/// </summary>
public sealed class CustomizeableToolBarPageViewModel : PlaygroundPageViewModel
{
    private string _eventLog = "Use the pencil button to enter edit mode.";
    private string _persistedConfiguration = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="CustomizeableToolBarPageViewModel"/> class.
    /// </summary>
    public CustomizeableToolBarPageViewModel()
        : base(
            "Controls",
            "CustomizeableToolBar",
            "Reorder, hide, persist, and reveal detail from an icon-only vertical rail.")
    {
        ResetCommand = new RelayCommand(_ => Reset());
        AddItemCommand = new RelayCommand(_ => AddItem());
        ReorderCommand = new RelayCommand(OnReordered);
        VisibilityChangedCommand = new RelayCommand(OnVisibilityChanged);
        CustomizationCompletedCommand = new RelayCommand(_ => SaveConfiguration());
        CustomizationCanceledCommand = new RelayCommand(_ =>
        {
            EventLog = "Customization canceled; the original order and visibility were restored.";
            UpdateConfigurationPreview();
        });

        Reset();
    }

    /// <summary>
    /// Gets the horizontal sample entries.
    /// </summary>
    public ObservableCollection<PlaygroundToolBarItem> HorizontalItems { get; } = [];

    /// <summary>
    /// Gets the vertical sample entries.
    /// </summary>
    public ObservableCollection<PlaygroundToolBarItem> VerticalItems { get; } = [];

    /// <summary>Gets the command that restores the sample entries.</summary>
    public ICommand ResetCommand { get; }

    /// <summary>Gets the command that appends a discovered sample entry.</summary>
    public ICommand AddItemCommand { get; }

    /// <summary>Gets the command notified after a reorder commits.</summary>
    public ICommand ReorderCommand { get; }

    /// <summary>Gets the command notified after item visibility changes.</summary>
    public ICommand VisibilityChangedCommand { get; }

    /// <summary>Gets the command notified after customization completes.</summary>
    public ICommand CustomizationCompletedCommand { get; }

    /// <summary>Gets the command notified after customization is canceled.</summary>
    public ICommand CustomizationCanceledCommand { get; }

    /// <summary>Gets the latest sample interaction description.</summary>
    public string EventLog
    {
        get => _eventLog;
        private set => SetField(ref _eventLog, value, nameof(EventLog));
    }

    /// <summary>Gets the representative stable-key persistence payload.</summary>
    public string PersistedConfiguration
    {
        get => _persistedConfiguration;
        private set => SetField(ref _persistedConfiguration, value, nameof(PersistedConfiguration));
    }

    private void Reset()
    {
        ReplaceItems(HorizontalItems);
        ReplaceItems(VerticalItems);
        EventLog = "Toolbar state reset. The Home entry is fixed and cannot be hidden.";
        UpdateConfigurationPreview();
    }

    private void AddItem()
    {
        int number = HorizontalItems.Count + 1;
        HorizontalItems.Add(new PlaygroundToolBarItem(
            $"dynamic-{number}",
            "\u2726",
            $"Dynamic {number}",
            "A newly discovered item appended after restored configuration."));
        EventLog = $"Added Dynamic {number}. New items naturally append to the current order.";
        UpdateConfigurationPreview();
    }

    private void OnReordered(object? parameter)
    {
        if (parameter is CustomizeableToolBarItemReorderedEventArgs args
            && args.Item is PlaygroundToolBarItem item)
        {
            EventLog = $"Moved {item.Label} from position {args.OldIndex + 1} to {args.NewIndex + 1}.";
            UpdateConfigurationPreview();
        }
    }

    private void OnVisibilityChanged(object? parameter)
    {
        if (parameter is CustomizeableToolBarItemVisibilityChangedEventArgs args
            && args.Item is PlaygroundToolBarItem item)
        {
            EventLog = args.IsVisible ? $"Showing {item.Label}." : $"Hiding {item.Label}.";
            UpdateConfigurationPreview();
        }
    }

    private void SaveConfiguration()
    {
        EventLog = "Customization committed. This is where B4U will persist the stable-key state.";
        UpdateConfigurationPreview();
    }

    private void UpdateConfigurationPreview()
    {
        var state = new
        {
            Order = HorizontalItems.Select(item => item.CustomizationKey).ToArray(),
            Hidden = HorizontalItems
                .Where(item => !item.IsToolbarVisible)
                .Select(item => item.CustomizationKey)
                .ToArray()
        };

        PersistedConfiguration = JsonSerializer.Serialize(state, new JsonSerializerOptions
        {
            WriteIndented = true
        });
    }

    private static void ReplaceItems(ObservableCollection<PlaygroundToolBarItem> items)
    {
        items.Clear();
        items.Add(new PlaygroundToolBarItem(
            "home",
            "\u2302",
            "Home",
            "Required launcher",
            canHide: false,
            canReorder: false));
        items.Add(new PlaygroundToolBarItem("pending", "\u2637", "Pending", "Opened and shelved work"));
        items.Add(new PlaygroundToolBarItem("history", "\u25F4", "History", "Submitted changelists"));
        items.Add(new PlaygroundToolBarItem("reviews", "\u2713", "Reviews", "Code review workspace"));
        items.Add(new PlaygroundToolBarItem("streams", "\u2461", "Streams", "Stream graph and navigation"));
        items.Add(new PlaygroundToolBarItem("settings", "\u2699", "Settings", "Application preferences"));
    }

    private void SetField(ref string field, string value, string propertyName)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        OnPropertyChanged(propertyName);
    }
}
