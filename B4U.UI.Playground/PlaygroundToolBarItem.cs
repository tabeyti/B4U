using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using B4U.UI.Controls;

namespace B4U.UI.Playground;

public sealed class PlaygroundToolBarItem : ICustomizeableToolBarItem, INotifyPropertyChanged
{
    private bool _isToolbarVisible = true;

    public PlaygroundToolBarItem(
        string customizationKey,
        string icon,
        string label,
        string description,
        bool canHide = true,
        bool canReorder = true)
    {
        CustomizationKey = customizationKey;
        Icon = icon;
        Label = label;
        Description = description;
        CanHide = canHide;
        CanReorder = canReorder;
        ActivateCommand = new RelayCommand(_ => ActivationCount++);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string CustomizationKey { get; }

    public string Icon { get; }

    public string Label { get; }

    public string Description { get; }

    public bool CanHide { get; }

    public bool CanReorder { get; }

    public ICommand ActivateCommand { get; }

    public bool IsToolbarVisible
    {
        get => _isToolbarVisible;
        set
        {
            if (_isToolbarVisible == value)
            {
                return;
            }

            _isToolbarVisible = value;
            OnPropertyChanged();
        }
    }

    private int _activationCount;

    public int ActivationCount
    {
        get => _activationCount;
        private set
        {
            _activationCount = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ActivityText));
        }
    }

    public string ActivityText => ActivationCount == 0 ? "Not launched" : $"Launched {ActivationCount} time(s)";

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
