using Avalonia.Controls;
using B4U.Configurations;
using B4U.Models;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class LayoutSettingsFunctionalTests
{
    [Fact]
    public void LayoutSettings_SaveLoadAndDelete_PerLayoutDockStateFiles()
    {
        string testDirectory = Path.Combine(
            AppContext.BaseDirectory,
            $"layout-functional-{Guid.NewGuid():N}");
        Directory.CreateDirectory(testDirectory);

        try
        {
            string settingsPath = Path.Combine(testDirectory, "layoutsettings.json");
            var settings = new LayoutSettings(settingsPath)
            {
                WindowLayout =
                {
                    State = WindowState.Minimized
                }
            };

            var layout = new LayoutDefinition
            {
                Id = "functional-layout",
                Name = "Functional Layout",
                Description = "Functional layout persistence test",
                IsDefault = true,
                SortOrder = 0
            };
            layout.GenerateDockLayoutFileName();

            settings.Layouts.Add(layout);
            settings.ActiveLayoutId = layout.Id;

            const string dockLayoutJson = "{\"id\":\"Root\",\"visibleDockables\":[]}";
            settings.SaveDockLayoutJson(layout, dockLayoutJson);
            settings.Save();

            Assert.Equal(WindowState.Normal, settings.WindowLayout.State);
            Assert.True(File.Exists(settingsPath));
            Assert.Equal(dockLayoutJson, settings.LoadDockLayoutJson(layout));
            Assert.Contains("\"ActiveLayoutId\": \"functional-layout\"", File.ReadAllText(settingsPath), StringComparison.Ordinal);

            settings.DeleteDockLayoutFile(layout);

            Assert.Null(settings.LoadDockLayoutJson(layout));
            Assert.False(File.Exists(Path.Combine(settings.LayoutDirectory, layout.DockLayoutFileName)));
        }
        finally
        {
            Directory.Delete(testDirectory, recursive: true);
        }
    }
}
