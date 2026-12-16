using Avalonia.Threading;
using Dock.Model.ReactiveUI.Controls;
using B4U.Common;
using B4U.Services.Base;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels;

public abstract partial class ToolViewModelBase : Tool
{
    [Reactive] private bool _isLoading;
    [Reactive] private bool _isPreferencePersistenceEnabled;
    private readonly List<ToolPreferenceRegistration> _toolPreferenceRegistrations = [];
    private IToolPreferenceService? _toolPreferenceService;
    private bool _isRestoringToolPreferences;
    private bool _toolPreferencesAreInitialized;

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
    /// Indicates whether this tool has UI preferences that can be persisted when the user opts in.
    /// </summary>
    public bool HasPersistablePreferences => _toolPreferenceRegistrations.Count > 0;

    /// <summary>
    /// Opens tool-specific settings. Tools without settings keep the default no-op behavior.
    /// </summary>
    [ReactiveCommand]
    public virtual Task OpenToolSettings()
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// Enables or disables persisted preferences for this tool.
    /// </summary>
    [ReactiveCommand]
    public void ToggleToolPreferencePersistence()
    {
        SetToolPreferencePersistence(!IsPreferencePersistenceEnabled);
    }

    /// <summary>
    /// Sets whether preferences for this tool are persisted.
    /// </summary>
    /// <param name="isEnabled">True to restore and save this tool's registered preferences.</param>
    public void SetToolPreferencePersistence(bool isEnabled)
    {
        if (_toolPreferenceService == null || !HasPersistablePreferences)
        {
            return;
        }

        IsPreferencePersistenceEnabled = isEnabled;
        _toolPreferenceService.SetEnabled(Id ?? string.Empty, IsPreferencePersistenceEnabled);
        if (IsPreferencePersistenceEnabled)
        {
            SaveRegisteredToolPreferences();
        }
    }

    /// <summary>
    /// Registers the preference persistence service for the current tool.
    /// Call this after setting <see cref="Dock.Model.Core.IDockable.Id"/>.
    /// </summary>
    /// <param name="toolPreferenceService">The preference service, or null to leave persistence disabled.</param>
    protected void InitializeToolPreferences(IToolPreferenceService? toolPreferenceService)
    {
        _toolPreferenceService = toolPreferenceService;
        IsPreferencePersistenceEnabled = _toolPreferenceService?.IsEnabled(Id ?? string.Empty) == true;
        if (!_toolPreferencesAreInitialized)
        {
            PropertyChanged += OnToolPropertyChanged;
            _toolPreferencesAreInitialized = true;
        }
    }

    /// <summary>
    /// Registers a tool property as an opt-in persisted preference.
    /// </summary>
    /// <typeparam name="T">The preference value type.</typeparam>
    /// <param name="key">Stable persisted key. Do not rename after release without migration.</param>
    /// <param name="propertyName">The generated property name that raises changes.</param>
    /// <param name="getter">Reads the current ViewModel value.</param>
    /// <param name="setter">Applies a restored ViewModel value.</param>
    protected void RegisterToolPreference<T>(string key, string propertyName, Func<T> getter, Action<T> setter)
    {
        _toolPreferenceRegistrations.Add(new ToolPreferenceRegistration(
            key,
            propertyName,
            () => _toolPreferenceService?.SetValue(Id ?? string.Empty, key, getter()),
            () =>
            {
                if (IsPreferencePersistenceEnabled
                    && _toolPreferenceService != null
                    && _toolPreferenceService.TryGetValue(Id ?? string.Empty, key, out T? value)
                    && value is not null)
                {
                    _isRestoringToolPreferences = true;
                    try
                    {
                        setter(value);
                    }
                    finally
                    {
                        _isRestoringToolPreferences = false;
                    }
                }
            }));

        _toolPreferenceRegistrations[^1].Restore();
        this.RaisePropertyChanged(nameof(HasPersistablePreferences));
    }

    private void OnToolPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isRestoringToolPreferences
            || !IsPreferencePersistenceEnabled
            || _toolPreferenceService == null
            || string.IsNullOrWhiteSpace(e.PropertyName))
        {
            return;
        }

        for (int i = 0; i < _toolPreferenceRegistrations.Count; i++)
        {
            ToolPreferenceRegistration registration = _toolPreferenceRegistrations[i];
            if (string.Equals(registration.PropertyName, e.PropertyName, StringComparison.Ordinal))
            {
                registration.Save();
                return;
            }
        }
    }

    private void SaveRegisteredToolPreferences()
    {
        for (int i = 0; i < _toolPreferenceRegistrations.Count; i++)
        {
            _toolPreferenceRegistrations[i].Save();
        }
    }

    private sealed class ToolPreferenceRegistration
    {
        public ToolPreferenceRegistration(string key, string propertyName, Action save, Action restore)
        {
            Key = key;
            PropertyName = propertyName;
            Save = save;
            Restore = restore;
        }

        public string Key { get; }

        public string PropertyName { get; }

        public Action Save { get; }

        public Action Restore { get; }
    }
}
