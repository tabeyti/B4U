using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace B4U.LaneGrapher.Themes;

public sealed class LaneGrapherTheme : Styles
{
    public LaneGrapherTheme(IServiceProvider? provider = null)
    {
        AvaloniaXamlLoader.Load(provider, this);
    }
}
