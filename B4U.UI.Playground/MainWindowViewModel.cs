using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Windows.Input;
using B4U.UI.Controls;

namespace B4U.UI.Playground;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private string _eventLog = "Use the pencil button to enter edit mode.";
    private string _persistedConfiguration = string.Empty;

    public MainWindowViewModel()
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

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<PlaygroundToolBarItem> HorizontalItems { get; } = [];

    public ObservableCollection<PlaygroundToolBarItem> VerticalItems { get; } = [];

    public ICommand ResetCommand { get; }

    public ICommand AddItemCommand { get; }

    public ICommand ReorderCommand { get; }

    public ICommand VisibilityChangedCommand { get; }

    public ICommand CustomizationCompletedCommand { get; }

    public ICommand CustomizationCanceledCommand { get; }

    public string EventLog
    {
        get => _eventLog;
        private set
        {
            _eventLog = value;
            OnPropertyChanged();
        }
    }

    public string PersistedConfiguration
    {
        get => _persistedConfiguration;
        private set
        {
            _persistedConfiguration = value;
            OnPropertyChanged();
        }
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
            "✦",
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
            "⌂",
            "Home",
            "Required launcher",
            canHide: false,
            canReorder: false));
        items.Add(new PlaygroundToolBarItem("pending", "☷", "Pending", "Opened and shelved work"));
        items.Add(new PlaygroundToolBarItem("history", "◴", "History", "Submitted changelists"));
        items.Add(new PlaygroundToolBarItem("reviews", "✓", "Reviews", "Code review workspace"));
        items.Add(new PlaygroundToolBarItem("streams", "⑂", "Streams", "Stream graph and navigation"));
        items.Add(new PlaygroundToolBarItem("settings", "⚙", "Settings", "Application preferences"));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
