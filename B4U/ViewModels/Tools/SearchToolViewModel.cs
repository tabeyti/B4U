using DynamicData;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Splat;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace B4U.ViewModels.Tools;

public partial class SearchToolViewModel : ToolViewModelBase
{
    private readonly PerforceService _perforceService;
    public INotificationService NotificationService { get; }

    [Reactive] private object? _selectedItem;
    // TODO: Debug
    [Reactive] private string _startCL = string.Empty;
    [Reactive] private string _endCL = string.Empty;
    [Reactive] private string _filePathQuery = string.Empty;

    public Dictionary<string, FileDiff> _cache = new();
    private readonly HistoryToolViewModel _historyToolViewModel;

    public SearchToolViewModel(
        INotificationService notificationService,
        PerforceService perforceService,
        HistoryToolViewModel historyToolViewModel)
    {
        NotificationService = notificationService;
        _perforceService = perforceService;
        _historyToolViewModel = historyToolViewModel;
        IconKey = "mdi-magnify";
        Id = Title = "Search";
    }

    [ReactiveCommand]
    private async Task Search()
    {
        if (string.IsNullOrEmpty(StartCL) || string.IsNullOrEmpty(EndCL)) return;

        IsLoading = true;
        string startCL = StartCL.Trim();
        string endCL = EndCL.Trim();
        string fileSpec = BuildSearchFileSpec();

        try
        {
            IReadOnlyList<ChangeRecord> changes = await _perforceService.GetChanges(fileSpec, startCL, endCL);
            await _historyToolViewModel.ShowChangelistResultsAsync(
                changes,
                () => _perforceService.GetChanges(fileSpec, startCL, endCL));

            if (Locator.Current.GetService(typeof(DockFactory)) is DockFactory dockFactory)
            {
                dockFactory.ShowTool(_historyToolViewModel);
            }
        }
        finally
        {
            IsLoading = false;
        }
    }

    public void ResetForConnectionChange()
    {
        _cache.Clear();
        SelectedItem = null;
    }

    private string BuildSearchFileSpec()
    {
        string root = "//...";

        //string root = string.IsNullOrWhiteSpace(_appState.CurrentDepotPath)
        //    ? "//..."
        //    : NormalizePath(_appState.CurrentDepotPath);

        if (string.IsNullOrWhiteSpace(FilePathQuery))
        {
            return EnsureRecursivePath(root);
        }

        string query = NormalizePath(FilePathQuery).Trim();
        if (query.StartsWith("//", StringComparison.Ordinal))
        {
            return EnsureWildcardPattern(query);
        }

        string baseRoot = RemoveTrailingRecursive(root).TrimEnd('/');
        string relativePattern = query.TrimStart('/');
        relativePattern = EnsureWildcardPattern(relativePattern);
        return $"{baseRoot}/{relativePattern}";
    }

    private static string NormalizePath(string value) => value.Replace('\\', '/');

    private static string RemoveTrailingRecursive(string value)
    {
        const string recursiveSuffix = "/...";
        if (value.EndsWith(recursiveSuffix, StringComparison.Ordinal))
        {
            return value[..^recursiveSuffix.Length];
        }

        return value;
    }

    private static string EnsureRecursivePath(string path)
    {
        if (path.EndsWith("/...", StringComparison.Ordinal))
        {
            return path;
        }

        return $"{path.TrimEnd('/')}/...";
    }

    private static string EnsureWildcardPattern(string pattern)
    {
        if (pattern.Contains("...", StringComparison.Ordinal) || pattern.Contains('*'))
        {
            return pattern;
        }

        return Path.HasExtension(pattern) ? pattern : $".../{pattern}/...";
    }
}
