using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Dialog view model for selecting a label and tag operation.
/// </summary>
public partial class TagWithLabelDialogViewModel : DialogViewModelBase
{
    [Reactive] private string _sourceDescription = string.Empty;
    [Reactive] private string _selectedLabelName = string.Empty;
    [Reactive] private LabelTagOperationKind _selectedOperation;
    [Reactive] private string _previewOutput = string.Empty;
    [Reactive] private string _validationMessage = string.Empty;
    [Reactive] private TagWithLabelDialogAction _action = TagWithLabelDialogAction.Apply;

    public ObservableCollection<LabelRecord> Labels { get; } = [];
    public ObservableCollection<LabelTagOperationKind> AllowedOperations { get; } = [];
    public int FileSpecCount { get; private set; }

    public TagWithLabelDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        TagWithLabelDialogRequest request)
        : base(logger, notificationService)
    {
        SourceDescription = request.SourceDescription;
        FileSpecCount = request.FileSpecs.Count;
        PreviewOutput = request.PreviewOutput;

        foreach (LabelRecord label in request.Labels)
        {
            Labels.Add(label);
        }

        foreach (LabelTagOperationKind operation in request.AllowedOperations)
        {
            AllowedOperations.Add(operation);
        }

        SelectedOperation = AllowedOperations.Contains(request.DefaultOperation)
            ? request.DefaultOperation
            : AllowedOperations.FirstOrDefault();
        SelectedLabelName = Labels.FirstOrDefault()?.Label ?? string.Empty;
    }

    [ReactiveCommand]
    private async Task Preview()
    {
        if (!await ValidateAsync())
        {
            return;
        }

        Action = TagWithLabelDialogAction.Preview;
        DialogResult = true;
        Close();
    }

    public TagWithLabelDialogResult BuildResult()
    {
        return new TagWithLabelDialogResult
        {
            IsConfirmed = DialogResult == true,
            Action = Action,
            LabelName = SelectedLabelName.Trim(),
            Operation = SelectedOperation
        };
    }

    protected override async Task<bool> OnOKAsync()
    {
        Action = TagWithLabelDialogAction.Apply;
        return await base.OnOKAsync();
    }

    protected override async Task<bool> ValidateAsync()
    {
        ValidationMessage = string.Empty;
        if (string.IsNullOrWhiteSpace(SelectedLabelName))
        {
            ValidationMessage = "Select a label.";
            await _notificationService.NotifyWarning(ValidationMessage);
            return false;
        }

        if (FileSpecCount == 0)
        {
            ValidationMessage = "No file specs available for this operation.";
            await _notificationService.NotifyWarning(ValidationMessage);
            return false;
        }

        return true;
    }
}
