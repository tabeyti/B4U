using System.Collections.ObjectModel;
using Avalonia.Media;
using B4U.Configuration;
using B4U.Models;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Splat;
using System.Reactive;
using System;
using System.Reactive.Linq;

namespace B4U.ViewModels.Tools.Pending;

/// <summary>
/// Represents a user-defined group of changelists.
/// Groups allow users to organize their pending changelists into logical collections.
/// </summary>
public partial class ChangeGroupItemViewModel : ViewModelBase
{
    public ChangeGroup Model { get; }

    [Reactive] private string _id = string.Empty;
    [Reactive] private string _title = string.Empty;
    [Reactive] private bool _isExpanded;
    [Reactive] private HsvColor _borderColor;

    public ObservableCollection<string> ChangeIds { get; } = new();

    private readonly UserSettings _userSettings;

    public ChangeGroupItemViewModel(ChangeGroup model)
    {
        Model = model;
        Id = model.Id;
        Title = model.Title;
        BorderColor = Color.Parse(model.BorderColor).ToHsv();
        IsExpanded = true;
        foreach (var cid in model.ChangeIds) ChangeIds.Add(cid);

        _userSettings = Locator.Current.GetService<UserSettings>()!;
    }

    public void SyncToModel()
    {
        Model.Title = Title;
        Model.BorderColor = BorderColor.ToRgb().ToString();
        Model.ChangeIds.Clear();
        Model.ChangeIds.AddRange(ChangeIds);
        Model.UpdatedUtc = System.DateTime.UtcNow;
        _userSettings.Save();
    }

    [ReactiveCommand]
    public void Debug()
    {
    }
}
