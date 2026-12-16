using Avalonia.Controls;
using Avalonia.Controls.Models.TreeDataGrid;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using B4U.Controls;
using B4U.ViewModels;

namespace B4U.Tests;

public sealed class FlatFileGridAdapterTests
{
    [AvaloniaFact]
    public void FileEmptyState_TracksLoadingAndFilteredRowsWithoutInterceptingInput()
    {
        var adapter = CreateAdapter();
        var grid = new FlatFileGridControl { DataContext = adapter };
        var window = new Window { Content = grid };
        try
        {
            var root = new Uri("avares://B4U/");
            window.Styles.Add(new StyleInclude(root) { Source = new Uri(root, "Styles/Controls/Workspace.axaml") });
            window.Show();
            var hint = Assert.IsType<ContentControl>(grid.FindControl<ContentControl>("FileEmptyState"));
            Assert.Equal(IFlatFileGridViewModel.DefaultEmptyMessage, hint.Content);
            Assert.False(hint.IsHitTestVisible);
            Assert.True(hint.IsVisible);

            adapter.IsLoading = true;
            Assert.False(hint.IsVisible);
            adapter.ReplaceItems([new("//depot/a.cs", "edit", "text")]);
            adapter.IsLoading = false;
            Assert.False(hint.IsVisible);
            adapter.TextFilter = "missing";
            Assert.True(hint.IsVisible);
            adapter.TextFilter = string.Empty;
            Assert.False(hint.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void FilePager_TracksFilteredResults()
    {
        var adapter = CreateAdapter();
        var grid = new FlatFileGridControl { DataContext = adapter };
        var pager = grid.FindControl<Ursa.Controls.Pagination>("FilePager");
        Assert.NotNull(pager);
        Assert.False(pager.IsVisible);

        adapter.ReplaceItems([new("//depot/a.cs", "edit", "text")]);
        Assert.True(pager.IsVisible);

        adapter.TextFilter = "missing";
        Assert.False(pager.IsVisible);

        adapter.TextFilter = string.Empty;
        Assert.True(pager.IsVisible);
    }

    [AvaloniaFact]
    public void ReplaceItems_PagesRowsAndReportsTotal()
    {
        FlatFileGridAdapter<TestFileRow> adapter = CreateAdapter();
        adapter.PageSize = 2;

        adapter.ReplaceItems(
        [
            new("//depot/a.cs", "edit", "text"),
            new("//depot/b.cs", "add", "text"),
            new("//depot/c.bin", "delete", "binary")
        ]);

        Assert.Equal(3, adapter.TotalCount);
        Assert.Equal(2, adapter.DisplayableItems.Count);
        Assert.Equal("//depot/a.cs", adapter.DisplayableItems[0].Path);

        adapter.LoadPageCommand.Execute(2);

        Assert.Single(adapter.DisplayableItems);
        Assert.Equal("//depot/c.bin", adapter.DisplayableItems[0].Path);
    }

    [AvaloniaFact]
    public void TextFilter_ResetsPageAndSearchesConfiguredText()
    {
        FlatFileGridAdapter<TestFileRow> adapter = CreateAdapter();
        adapter.PageSize = 1;
        adapter.ReplaceItems(
        [
            new("//depot/a.cs", "edit", "text"),
            new("//depot/folder/readme.md", "add", "text")
        ]);
        adapter.LoadPageCommand.Execute(2);

        adapter.TextFilter = "readme";

        Assert.Equal(1, adapter.CurrentPage);
        Assert.Single(adapter.DisplayableItems);
        Assert.Equal("//depot/folder/readme.md", adapter.DisplayableItems[0].Path);
    }

    [AvaloniaFact]
    public void ActionAndTypeFilters_NarrowRows()
    {
        FlatFileGridAdapter<TestFileRow> adapter = CreateAdapter();
        adapter.ReplaceItems(
        [
            new("//depot/a.cs", "edit", "text"),
            new("//depot/b.txt", "add", "text"),
            new("//depot/c.bin", "add", "binary")
        ]);

        adapter.ActionFilter = "Add";
        adapter.TypeFilter = "binary";

        Assert.Single(adapter.DisplayableItems);
        Assert.Equal("//depot/c.bin", adapter.DisplayableItems[0].Path);
    }

    private static FlatFileGridAdapter<TestFileRow> CreateAdapter() =>
        new(
            "Files",
            static source => source.Columns.Add(new TextColumn<TestFileRow, string>("Path", static row => row.Path, width: new GridLength(1, GridUnitType.Star))),
            static row => row.Path,
            static row => row.Action,
            static row => row.Type,
            static row => [row.Path, row.FileName, row.Action, row.Type]);

    private sealed record TestFileRow(string Path, string Action, string Type)
    {
        public string FileName => Path.Split('/').LastOrDefault() ?? Path;
    }
}
