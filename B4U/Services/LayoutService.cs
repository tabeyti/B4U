using Dock.Model.Controls;
using Dock.Model.Core;
using B4U.Configurations;
using B4U.Models;
using B4U.Services.Base;
using B4U.ViewModels;
using Serilog;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace B4U.Services;

/// <summary>
/// Service for managing user-defined layouts.
/// Handles creation, editing, deletion, and switching between layouts.
/// </summary>
public class LayoutService : ILayoutService
{
    private readonly ILogger _logger;
    private readonly LayoutSettings _layoutSettings;
    private readonly DockFactory _dockFactory;
    private readonly IDockSerializer _dockSerializer;
    private readonly IDockState _dockState;
    private readonly INotificationService _notificationService;

    private IRootDock? _currentLayout;

    public event EventHandler<LayoutDefinition>? ActiveLayoutChanged;
    public event EventHandler? LayoutsChanged;

    public IReadOnlyList<LayoutDefinition> Layouts => _layoutSettings.Layouts
        .OrderBy(l => l.SortOrder)
        .ThenBy(l => l.Name)
        .ToList();

    public LayoutDefinition ActiveLayout => _layoutSettings.ActiveLayout;

    public LayoutService(
        ILogger logger,
        LayoutSettings layoutSettings,
        DockFactory dockFactory,
        IDockSerializer dockSerializer,
        IDockState dockState,
        INotificationService notificationService)
    {
        _logger = logger;
        _layoutSettings = layoutSettings;
        _dockFactory = dockFactory;
        _dockSerializer = dockSerializer;
        _dockState = dockState;
        _notificationService = notificationService;

        EnsureDefaultLayoutExists();
    }

    /// <summary>
    /// Sets the current dock layout reference for save operations.
    /// Called by MainWindowViewModel after loading.
    /// </summary>
    public void SetCurrentLayout(IRootDock? layout)
    {
        _currentLayout = layout;
    }

    private void EnsureDefaultLayoutExists()
    {
        if (_layoutSettings.Layouts.Count == 0)
        {
            var defaultLayout = LayoutDefinition.CreateDefault();
            _layoutSettings.Layouts.Add(defaultLayout);
            _layoutSettings.ActiveLayoutId = defaultLayout.Id;
            _layoutSettings.Save();
            _logger.Information("Created default layout");
        }
    }

    public LayoutDefinition CreateLayout(string name, string description, string iconKey, string iconColor, bool isDefault)
    {
        var layout = new LayoutDefinition
        {
            Name = name.Trim(),
            Description = description?.Trim() ?? string.Empty,
            IconKey = iconKey,
            IconColor = iconColor,
            IsDefault = isDefault,
            SortOrder = _layoutSettings.Layouts.Count
        };
        layout.GenerateDockLayoutFileName();
        if (null != _currentLayout)
            _dockState.Save(_currentLayout);

        // If this is set as default, clear default flag from other layouts
        if (isDefault)
        {
            foreach (var existingLayout in _layoutSettings.Layouts)
            {
                existingLayout.IsDefault = false;
            }
        }

        _layoutSettings.Layouts.Add(layout);
        _layoutSettings.Save();
        SaveLayout(layout);

        _logger.Information("Created layout: {LayoutName} ({LayoutId})", layout.Name, layout.Id);
        LayoutsChanged?.Invoke(this, EventArgs.Empty);

        return layout;
    }

    public bool UpdateLayout(string layoutId, string name, string description, string iconKey, string iconColor, bool isDefault)
    {
        var layout = _layoutSettings.Layouts.FirstOrDefault(l => l.Id == layoutId);
        if (layout == null)
        {
            _logger.Warning("Layout not found for update: {LayoutId}", layoutId);
            return false;
        }

        layout.Name = name.Trim();
        layout.Description = description?.Trim() ?? string.Empty;
        layout.IconKey = iconKey;
        layout.IconColor = iconColor;
        layout.UpdatedUtc = DateTime.UtcNow;

        // Handle default flag
        if (isDefault && !layout.IsDefault)
        {
            foreach (var existingLayout in _layoutSettings.Layouts)
            {
                existingLayout.IsDefault = false;
            }
            layout.IsDefault = true;
        }
        else if (!isDefault && layout.IsDefault)
        {
            // Don't allow removing default if this is the only layout
            if (_layoutSettings.Layouts.Count > 1)
            {
                layout.IsDefault = false;
            }
        }

        _layoutSettings.Save();

        _logger.Information("Updated layout: {LayoutName} ({LayoutId})", layout.Name, layout.Id);
        LayoutsChanged?.Invoke(this, EventArgs.Empty);

        return true;
    }

    public bool DeleteLayout(string layoutId)
    {
        var layout = _layoutSettings.Layouts.FirstOrDefault(l => l.Id == layoutId);
        if (layout == null)
        {
            _logger.Warning("Layout not found for deletion: {LayoutId}", layoutId);
            return false;
        }

        // Don't allow deleting the last layout
        if (_layoutSettings.Layouts.Count <= 1)
        {
            _logger.Warning("Cannot delete the last remaining layout");
            _ = _notificationService.NotifyWarning("Cannot delete the last remaining layout.");
            return false;
        }

        // Don't allow deleting the active layout
        if (_layoutSettings.ActiveLayoutId == layoutId)
        {
            _logger.Warning("Cannot delete the currently active layout");
            _ = _notificationService.NotifyWarning("Cannot delete the currently active layout. Switch to another layout first.");
            return false;
        }

        // Delete the dock layout file
        _layoutSettings.DeleteDockLayoutFile(layout);

        // Remove from collection
        _layoutSettings.Layouts.Remove(layout);

        // If this was the default, make another layout the default
        if (layout.IsDefault && _layoutSettings.Layouts.Count > 0)
        {
            _layoutSettings.Layouts[0].IsDefault = true;
        }

        _layoutSettings.Save();

        _logger.Information("Deleted layout: {LayoutName} ({LayoutId})", layout.Name, layout.Id);
        LayoutsChanged?.Invoke(this, EventArgs.Empty);

        return true;
    }

    public async Task<bool> SwitchToLayoutAsync(string layoutId)
    {
        if (_layoutSettings.ActiveLayoutId == layoutId)
        {
            _logger.Debug("Already on layout {LayoutId}", layoutId);
            return true;
        }

        var targetLayout = _layoutSettings.Layouts.FirstOrDefault(l => l.Id == layoutId);
        if (targetLayout == null)
        {
            _logger.Warning("Layout not found for switch: {LayoutId}", layoutId);
            return false;
        }

        try
        {
            // Update active layout ID
            _layoutSettings.ActiveLayoutId = layoutId;
            _layoutSettings.Save();

            _logger.Information("Switched to layout: {LayoutName} ({LayoutId})", targetLayout.Name, targetLayout.Id);
            ActiveLayoutChanged?.Invoke(this, targetLayout);

            return true;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to switch to layout {LayoutId}", layoutId);
            await _notificationService.NotifyError(ex, "Failed to switch layout");
            return false;
        }
    }

    public void SaveLayout(LayoutDefinition? layout)
    {
        if (null == layout)
            return;

        layout.GenerateDockLayoutFileName();

        string? serializedLayout = SerializeCurrentLayout();
        if (string.IsNullOrWhiteSpace(serializedLayout))
        {
            _logger.Warning("No current dock layout available to save for: {LayoutName}", layout.Name);
            return;
        }

        _layoutSettings.SaveDockLayoutJson(layout, serializedLayout);
        layout.UpdatedUtc = DateTime.UtcNow;
        _layoutSettings.Save();

        _logger.Information("Saved layout state for: {LayoutName}", layout.Name);
        LayoutsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SaveCurrentLayoutState()
    {
        SaveLayout(_layoutSettings.ActiveLayout);
    }

    private string? SerializeCurrentLayout()
    {
        if (_currentLayout == null)
        {
            return null;
        }

        try
        {
            _dockState.Save(_currentLayout);
            return _dockSerializer.Serialize(_currentLayout);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to serialize current dock layout state");
            return null;
        }
    }

    public (bool IsValid, string ErrorMessage) ValidateLayoutName(string name, string? excludeLayoutId = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return (false, "Layout name is required.");
        }

        string trimmedName = name.Trim();
        if (trimmedName.Length > 50)
        {
            return (false, "Layout name must be 50 characters or less.");
        }

        // Check for duplicate names (case-insensitive)
        bool isDuplicate = _layoutSettings.Layouts.Any(l =>
            l.Name.Equals(trimmedName, StringComparison.OrdinalIgnoreCase) &&
            (excludeLayoutId == null || l.Id != excludeLayoutId));

        if (isDuplicate)
        {
            return (false, "A layout with this name already exists.");
        }

        return (true, string.Empty);
    }

    /// <summary>
    /// Loads the dock layout for the active layout definition.
    /// Returns the loaded layout or creates a new default if none exists.
    /// </summary>
    public IRootDock? LoadActiveLayout()
    {
        var activeLayout = _layoutSettings.ActiveLayout;
        string? dockLayoutJson = _layoutSettings.LoadDockLayoutJson(activeLayout);

        // Fall back to legacy dock layout if no layout-specific file exists
        if (string.IsNullOrWhiteSpace(dockLayoutJson))
        {
            dockLayoutJson = _layoutSettings.LoadDockLayoutJson();
        }

        if (!string.IsNullOrWhiteSpace(dockLayoutJson))
        {
            try
            {
                using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(dockLayoutJson));
                var restoredLayout = _dockSerializer.Load<IRootDock?>(stream);
                if (restoredLayout != null)
                {
                    _dockFactory.InitLayout(restoredLayout);
                    _dockState.Restore(restoredLayout);
                    _currentLayout = restoredLayout;
                    _logger.Information("Loaded dock layout for: {LayoutName}", activeLayout.Name);
                    return restoredLayout;
                }
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Failed to restore dock layout for {LayoutName}, falling back to default", activeLayout.Name);
            }
        }

        // Create default layout
        var defaultLayout = _dockFactory.CreateLayout();
        if (defaultLayout != null)
        {
            _dockFactory.InitLayout(defaultLayout);
            _currentLayout = defaultLayout;
        }

        return defaultLayout;
    }
}
