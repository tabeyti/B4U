using B4U.Models.Onboarding;
using B4U.ViewModels;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Navigation state for a single onboarding step.
/// </summary>
public partial class OnboardingStepViewModel : ViewModelBase
{
    public OnboardingStepViewModel(OnboardingStepId id, string title, string description, string iconKey)
    {
        Id = id;
        Title = title;
        Description = description;
        IconKey = iconKey;
    }

    public OnboardingStepId Id { get; }

    public string Title { get; }

    public string Description { get; }

    public string IconKey { get; }

    [Reactive] private bool _isSelected;
    [Reactive] private bool _isComplete;
    [Reactive] private string _statusIconKey = string.Empty;
}
