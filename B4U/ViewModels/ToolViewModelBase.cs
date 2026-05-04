using Avalonia.Threading;
using Dock.Model.ReactiveUI.Controls;
using B4U.Common;
using System.Threading.Tasks;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels;

public abstract partial class ToolViewModelBase : Tool
{
    [Reactive] private bool _isLoading;

    // Override to DispatcherPriority.Default in tests — the Avalonia headless
    // dispatcher does not pump Background-priority items during Task.Delay polls.
    internal DispatcherPriority DeferredDispatchPriority { get; set; } = DispatcherPriority.Background;

    protected ToolViewModelBase()
    {
        DockGroup = "Tools";
        CanDockAsDocument = false;
    }

    /// <summary>
    /// Material Design icon key for this tool (e.g. "mdi-file-tree").
    /// </summary>
    public string IconKey { get; set; } = AppIconKeys.ToolDefault;

    /// <summary>
    /// Indicates whether this tool exposes user-configurable settings.
    /// Dock chrome uses this to show a generic settings entry.
    /// </summary>
    public virtual bool HasToolSettings => false;

    /// <summary>
    /// Opens tool-specific settings. Tools without settings keep the default no-op behavior.
    /// </summary>
    [ReactiveCommand]
    public virtual Task OpenToolSettings()
    {
        return Task.CompletedTask;
    }
}
