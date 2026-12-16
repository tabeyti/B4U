using Avalonia;
using Avalonia.Styling;
using Semi.Avalonia;

namespace B4U.ShaderWorkbench;

/// <summary>Theme schemes available in B4U and the shader workbench.</summary>
public enum WorkbenchTheme
{
    Dark,
    Light,
    Aquatic,
    Desert,
    Dusk,
    NightSky
}

/// <summary>Display option for a B4U theme scheme.</summary>
public sealed record WorkbenchThemeOption(string Name, WorkbenchTheme Theme);

/// <summary>Applies a selected theme without coupling the workbench ViewModel to Avalonia.</summary>
public interface IWorkbenchThemeService
{
    void Apply(WorkbenchTheme theme);
}

/// <summary>Applies workbench theme selections to the current Avalonia application.</summary>
public sealed class AvaloniaWorkbenchThemeService : IWorkbenchThemeService
{
    public void Apply(WorkbenchTheme theme)
    {
        if (Application.Current is not Application application) return;
        application.RequestedThemeVariant = theme switch
        {
            WorkbenchTheme.Light => ThemeVariant.Light,
            WorkbenchTheme.Aquatic => SemiTheme.Aquatic,
            WorkbenchTheme.Desert => SemiTheme.Desert,
            WorkbenchTheme.Dusk => SemiTheme.Dusk,
            WorkbenchTheme.NightSky => SemiTheme.NightSky,
            _ => ThemeVariant.Dark
        };
    }
}
