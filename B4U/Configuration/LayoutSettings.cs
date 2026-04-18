using Avalonia.Controls;
using Avalonia;
using System.Text.Json.Serialization;
using System.Text.Json;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using B4U.ViewModels;
using B4U.Models;
using ReactiveUI.SourceGenerators;

namespace B4U.Configurations
{
    public class LayoutSettings
    {
        private const string DefaultDockLayoutFileName = "docklayout.json";

        /// <summary>
        /// The main window's size/position information.
        /// </summary>
        public WindowLayout WindowLayout { get; set; }

        /// <summary>
        /// Legacy serialized dock layout JSON persisted inside layoutsettings.json.
        /// Kept for backward compatibility with older installs.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? DockLayoutJson { get; set; }

        /// <summary>
        /// File name used to persist dock layout JSON separately from layoutsettings.json.
        /// Legacy property - new layouts use LayoutDefinition.DockLayoutFileName.
        /// </summary>
        public string DockLayoutFileName { get; set; } = DefaultDockLayoutFileName;

        /// <summary>
        /// Collection of user-defined layouts.
        /// </summary>
        public List<LayoutDefinition> Layouts { get; set; } = new();

        /// <summary>
        /// ID of the currently active layout.
        /// </summary>
        public string? ActiveLayoutId { get; set; }

        /// <summary>
        /// The directory where this configuration is saved.
        /// </summary>
        [JsonIgnore]
        public string FilePath { get; private set; }

        /// <summary>
        /// Directory where layout files are stored.
        /// </summary>
        [JsonIgnore]
        public string LayoutDirectory => Path.GetDirectoryName(FilePath) ?? string.Empty;

        public LayoutSettings(string filePath)
        {
            FilePath = filePath;
            WindowLayout = new WindowLayout();
        }

        [JsonIgnore]
        public string DockLayoutFilePath
        {
            get
            {
                string directory = Path.GetDirectoryName(FilePath) ?? string.Empty;
                string fileName = string.IsNullOrWhiteSpace(DockLayoutFileName)
                    ? DefaultDockLayoutFileName
                    : DockLayoutFileName;
                return Path.Combine(directory, fileName);
            }
        }

        /// <summary>
        /// Gets the currently active layout, or creates a default one if none exists.
        /// </summary>
        [JsonIgnore]
        public LayoutDefinition ActiveLayout
        {
            get
            {
                // Try to find the active layout by ID
                if (!string.IsNullOrEmpty(ActiveLayoutId))
                {
                    var layout = Layouts.FirstOrDefault(l => l.Id == ActiveLayoutId);
                    if (layout != null) return layout;
                }

                // Try to find the default layout
                var defaultLayout = Layouts.FirstOrDefault(l => l.IsDefault);
                if (defaultLayout != null)
                {
                    ActiveLayoutId = defaultLayout.Id;
                    return defaultLayout;
                }

                // If no layouts exist, create and add a default one
                if (Layouts.Count == 0)
                {
                    var newDefault = LayoutDefinition.CreateDefault();
                    Layouts.Add(newDefault);
                    ActiveLayoutId = newDefault.Id;
                    return newDefault;
                }

                // Fall back to first layout
                ActiveLayoutId = Layouts[0].Id;
                return Layouts[0];
            }
        }

        /// <summary>
        /// Reads the persisted dock layout JSON from the dedicated layout file,
        /// falling back to the legacy DockLayoutJson property.
        /// </summary>
        public string? LoadDockLayoutJson()
        {
            if (File.Exists(DockLayoutFilePath))
            {
                return File.ReadAllText(DockLayoutFilePath);
            }

            return DockLayoutJson;
        }

        /// <summary>
        /// Loads dock layout JSON for a specific layout definition.
        /// </summary>
        public string? LoadDockLayoutJson(LayoutDefinition layout)
        {
            if (layout == null || string.IsNullOrEmpty(layout.DockLayoutFileName))
                return null;

            string filePath = Path.Combine(LayoutDirectory, layout.DockLayoutFileName);
            if (File.Exists(filePath))
            {
                return File.ReadAllText(filePath);
            }

            return null;
        }

        /// <summary>
        /// Writes dock layout JSON to the dedicated layout file and clears legacy inline payload.
        /// </summary>
        public void SaveDockLayoutJson(string dockLayoutJson)
        {
            File.WriteAllText(DockLayoutFilePath, dockLayoutJson);
            DockLayoutJson = null;
        }

        /// <summary>
        /// Saves dock layout JSON for a specific layout definition.
        /// </summary>
        public void SaveDockLayoutJson(LayoutDefinition layout, string dockLayoutJson)
        {
            if (layout == null || string.IsNullOrEmpty(layout.DockLayoutFileName))
                return;

            string filePath = Path.Combine(LayoutDirectory, layout.DockLayoutFileName);
            File.WriteAllText(filePath, dockLayoutJson);
        }

        /// <summary>
        /// Deletes the dock layout file for a specific layout definition.
        /// </summary>
        public void DeleteDockLayoutFile(LayoutDefinition layout)
        {
            if (layout == null || string.IsNullOrEmpty(layout.DockLayoutFileName))
                return;

            string filePath = Path.Combine(LayoutDirectory, layout.DockLayoutFileName);
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }

        /// <summary>
        /// Saves the current instance's state to the settings file location.
        /// </summary>
        public void Save()
        {
            // Never save minimized window state as it causes issues on reopen.
            if (WindowLayout.State == WindowState.Minimized)
            {
                WindowLayout.State = WindowState.Normal;
            }

            File.WriteAllText(FilePath,
              JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    public partial class WindowLayout : ViewModelBase
    {
        [Reactive]
        public int Width { get; set; } = 800;

        [Reactive]
        public int Height { get; set; } = 1000;

        [Reactive]
        public WindowState State { get; set; } = WindowState.Normal;

        [Reactive]
        public Position? Position { get; set; } = default;

        public WindowLayout()
        {
        }
    }

    /// <summary>
    /// Our wrapper around the sealed class PixelPoint in order to allow
    /// configuration binding of X,Y values.
    /// </summary>
    public partial class Position : ViewModelBase
    {
        [Reactive]
        public int X { get; set; } = 0;

        [Reactive]
        public int Y { get; set; } = 0;

        public Position() { }

        public Position(PixelPoint point)
        {
            X = point.X;
            Y = point.Y;
        }
        public Position(int x, int y)
        {
            X = x;
            Y = y;
        }

        public PixelPoint GetPixelPoint()
        {
            return new PixelPoint(X, Y);
        }

        public void Update(PixelPoint point)
        {
            X = point.X;
            Y = point.Y;
        }
    }
}
