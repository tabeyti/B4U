using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Services.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels;

/// <summary>
/// ViewModel for the P4V-style Go To Spec mini dialog opened with Ctrl+G.
/// </summary>
public partial class GoToSpecViewModel : ViewModelBase
{
    private readonly IGoToSpecService _goToSpecService;

    public GoToSpecViewModel(IGoToSpecService goToSpecService)
    {
        _goToSpecService = goToSpecService;
        Targets = new ObservableCollection<GoToSpecTarget>(GoToSpecTarget.Defaults);
        SelectedTarget = Targets[0];

        this.WhenAnyValue(vm => vm.SelectedIndex)
            .Subscribe(index =>
            {
                if (index >= 0 && index < Targets.Count)
                {
                    SelectedTarget = Targets[index];
                }
            });
    }

    /// <summary>
    /// Gets the selectable spec targets.
    /// </summary>
    public ObservableCollection<GoToSpecTarget> Targets { get; }

    /// <summary>
    /// Gets or sets whether the dialog is visible.
    /// </summary>
    [Reactive] private bool _isOpen;

    /// <summary>
    /// Gets or sets the currently selected target.
    /// </summary>
    [Reactive] private GoToSpecTarget _selectedTarget;

    /// <summary>
    /// Gets or sets the selected target index.
    /// </summary>
    [Reactive] private int _selectedIndex;

    /// <summary>
    /// Gets or sets the user-entered spec name or number.
    /// </summary>
    [Reactive] private string _specText = string.Empty;

    /// <summary>
    /// Opens the dialog with Changelist selected by default.
    /// </summary>
    public void Open()
    {
        SelectedIndex = 0;
        SelectedTarget = Targets[0];
        SpecText = string.Empty;
        IsOpen = true;
    }

    /// <summary>
    /// Selects the next target.
    /// </summary>
    public void SelectNext()
    {
        SelectedIndex = (SelectedIndex + 1) % Targets.Count;
        SelectedTarget = Targets[SelectedIndex];
    }

    /// <summary>
    /// Selects the previous target.
    /// </summary>
    public void SelectPrevious()
    {
        SelectedIndex = (SelectedIndex - 1 + Targets.Count) % Targets.Count;
        SelectedTarget = Targets[SelectedIndex];
    }

    /// <summary>
    /// Opens the selected spec.
    /// </summary>
    [ReactiveCommand]
    private async Task Confirm()
    {
        GoToSpecTarget target = SelectedTarget;
        string specText = SpecText;
        IsOpen = false;
        await _goToSpecService.GoToSpecAsync(target.Kind, specText);
    }

    /// <summary>
    /// Closes the dialog without opening anything.
    /// </summary>
    [ReactiveCommand]
    private void Cancel()
    {
        IsOpen = false;
    }
}
