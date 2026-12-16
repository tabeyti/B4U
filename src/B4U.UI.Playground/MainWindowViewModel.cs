using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace B4U.UI.Playground;

/// <summary>
/// Owns explicit playground page registration and navigation state.
/// </summary>
public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private PlaygroundPageViewModel _selectedPage;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindowViewModel"/> class.
    /// </summary>
    public MainWindowViewModel()
    {
        Pages =
        [
            new OverviewPageViewModel(),
            new CustomizeableToolBarPageViewModel(),
            new EffectsPageViewModel(),
            new CompanionLabsPageViewModel()
        ];
        _selectedPage = Pages[0];
    }

    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Gets the explicitly registered playground pages.
    /// </summary>
    public IReadOnlyList<PlaygroundPageViewModel> Pages { get; }

    /// <summary>
    /// Gets or sets the page displayed in the gallery content area.
    /// </summary>
    public PlaygroundPageViewModel SelectedPage
    {
        get => _selectedPage;
        set
        {
            if (ReferenceEquals(_selectedPage, value))
            {
                return;
            }

            _selectedPage = value;
            OnPropertyChanged();
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
