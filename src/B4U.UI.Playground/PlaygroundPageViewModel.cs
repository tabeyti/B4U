using System.ComponentModel;

namespace B4U.UI.Playground;

/// <summary>
/// Describes one explicitly registered playground destination.
/// </summary>
public abstract class PlaygroundPageViewModel : INotifyPropertyChanged
{
    protected PlaygroundPageViewModel(string category, string title, string description)
    {
        Category = category;
        Title = title;
        Description = description;
    }

    /// <summary>
    /// Gets the navigation category.
    /// </summary>
    public string Category { get; }

    /// <summary>
    /// Gets the page title.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the short page purpose displayed by the shell.
    /// </summary>
    public string Description { get; }

    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Raises <see cref="PropertyChanged"/> for a derived page property.
    /// </summary>
    /// <param name="propertyName">The changed property name.</param>
    protected void OnPropertyChanged(string propertyName) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
