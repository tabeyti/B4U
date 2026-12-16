using B4U.Services.Base;
using ReactiveUI;
using System;

namespace B4U.ViewModels.Tools.Pending;

public partial class PendingViewModel
{
    private const string OpenedGridPreferencePrefix = "OpenedFiles";
    private const string ShelvedGridPreferencePrefix = "ShelvedFiles";
    private const string TextFilterPreferenceName = nameof(PendingChangeGridViewModel.TextFilter);
    private const string ActionFilterPreferenceName = nameof(PendingChangeGridViewModel.ActionFilter);
    private const string TypeFilterPreferenceName = nameof(PendingChangeGridViewModel.TypeFilter);
    private const string ShowFileNameOnlyPreferenceName = nameof(PendingChangeGridViewModel.ShowFileNameOnly);

    private void InitializePendingPreferences(IToolPreferenceService? toolPreferenceService)
    {
        InitializeToolPreferences(toolPreferenceService);
        RegisterToolPreference(nameof(LayoutMode), nameof(LayoutMode), () => LayoutMode, value => LayoutMode = value);
        RegisterToolPreference(nameof(SortMode), nameof(SortMode), () => SortMode, value => SortMode = value);
        RegisterToolPreference(nameof(DescriptionFilter), nameof(DescriptionFilter), () => DescriptionFilter, value => DescriptionFilter = value ?? string.Empty);
        RegisterToolPreference(nameof(FilterByCurrentWorkspace), nameof(FilterByCurrentWorkspace), () => FilterByCurrentWorkspace, value => FilterByCurrentWorkspace = value);
        RegisterToolPreference(nameof(ShowGroups), nameof(ShowGroups), () => ShowGroups, value => ShowGroups = value);
        RegisterGridToolPreferences(DetailsPanel.OpenedFilesGrid, OpenedGridPreferencePrefix);
        RegisterGridToolPreferences(DetailsPanel.ShelvedFilesGrid, ShelvedGridPreferencePrefix);
    }

    private void RegisterGridToolPreferences(PendingChangeGridViewModel grid, string prefix)
    {
        string textFilterKey = BuildGridPreferenceKey(prefix, TextFilterPreferenceName);
        string actionFilterKey = BuildGridPreferenceKey(prefix, ActionFilterPreferenceName);
        string typeFilterKey = BuildGridPreferenceKey(prefix, TypeFilterPreferenceName);
        string showFileNameOnlyKey = BuildGridPreferenceKey(prefix, ShowFileNameOnlyPreferenceName);

        ForwardGridPreferenceChanges(grid, prefix);

        RegisterToolPreference(textFilterKey, textFilterKey, () => grid.TextFilter, value => grid.TextFilter = value ?? string.Empty);
        RegisterToolPreference(actionFilterKey, actionFilterKey, () => grid.ActionFilter, value => grid.ActionFilter = value ?? string.Empty);
        RegisterToolPreference(typeFilterKey, typeFilterKey, () => grid.TypeFilter, value => grid.TypeFilter = value ?? string.Empty);
        RegisterToolPreference(showFileNameOnlyKey, showFileNameOnlyKey, () => grid.ShowFileNameOnly, value => grid.ShowFileNameOnly = value);
    }

    private void ForwardGridPreferenceChanges(PendingChangeGridViewModel grid, string prefix)
    {
        grid.PropertyChanged += (_, e) =>
        {
            if (string.IsNullOrWhiteSpace(e.PropertyName)
                || !IsPersistedGridPreference(e.PropertyName))
            {
                return;
            }

            this.RaisePropertyChanged(BuildGridPreferenceKey(prefix, e.PropertyName));
        };
    }

    private static bool IsPersistedGridPreference(string propertyName) =>
        string.Equals(propertyName, TextFilterPreferenceName, StringComparison.Ordinal)
        || string.Equals(propertyName, ActionFilterPreferenceName, StringComparison.Ordinal)
        || string.Equals(propertyName, TypeFilterPreferenceName, StringComparison.Ordinal)
        || string.Equals(propertyName, ShowFileNameOnlyPreferenceName, StringComparison.Ordinal);

    private static string BuildGridPreferenceKey(string prefix, string propertyName) =>
        $"{prefix}.{propertyName}";
}
