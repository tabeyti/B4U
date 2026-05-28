using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Reactive;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs;

public enum StreamSpecDialogMode
{
    ReadOnly,
    Edit,
    Create
}

public partial class StreamSpecDialogViewModel : DialogViewModelBase
{
    public StreamSpecDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        StreamSpecRecord spec,
        StreamSpecDialogMode mode)
        : base(logger, notificationService)
    {
        Spec = spec;
        Mode = mode;
        Title = mode switch
        {
            StreamSpecDialogMode.ReadOnly => $"Stream Spec: {spec.Stream}",
            StreamSpecDialogMode.Create => "Create Stream Spec",
            _ => $"Edit Stream Spec: {spec.Stream}"
        };
        PrimaryActionText = mode == StreamSpecDialogMode.Create ? "Create" : "Save";
        bool startsInReadOnly = mode == StreamSpecDialogMode.ReadOnly;
        IsReadOnly = startsInReadOnly;
        IsEditable = !startsInReadOnly;
        CanEnterEditMode = startsInReadOnly;
        EditCommand = ReactiveCommand.Create(EnterEditMode, this.WhenAnyValue(vm => vm.CanEnterEditMode));

        Stream = spec.Stream;
        Name = spec.Name;
        Parent = spec.Parent;
        Type = string.IsNullOrWhiteSpace(spec.Type) ? "development" : spec.Type;
        Owner = spec.Owner;
        ParentView = spec.ParentView;
        Options = spec.Options;
        Description = spec.Description;
        PathsText = spec.PathsText;
        RemappedText = spec.RemappedText;
        IgnoredText = spec.IgnoredText;
        ChangeView = spec.ChangeView;
        ComponentsText = spec.ComponentsText;
        RawSpecText = string.IsNullOrWhiteSpace(spec.RawSpecText) ? BuildWorkingSpec().RawSpecText : spec.RawSpecText;

        this.WhenAnyValue(vm => vm.Stream, vm => vm.Type, vm => vm.Parent, (stream, type, parent) => (stream, type, parent))
            .Subscribe(_ =>
            {
                if (!IsReadOnly)
                {
                    ValidationMessage = string.Empty;
                }
            });
    }

    public StreamSpecRecord Spec { get; }
    public StreamSpecDialogMode Mode { get; }
    public ReactiveCommand<Unit, Unit> EditCommand { get; }
    public string PrimaryActionText { get; }
    public string Title { get; }
    [Reactive] private bool _isReadOnly;
    [Reactive] private bool _isEditable;
    [Reactive] private bool _canEnterEditMode;

    [Reactive] private string _stream = string.Empty;
    [Reactive] private string _name = string.Empty;
    [Reactive] private string _parent = "none";
    [Reactive] private string _type = "development";
    [Reactive] private string _owner = string.Empty;
    [Reactive] private string _parentView = string.Empty;
    [Reactive] private string _options = "allsubmit unlocked toparent fromparent mergedown";
    [Reactive] private string _description = string.Empty;
    [Reactive] private string _pathsText = "share ...";
    [Reactive] private string _remappedText = string.Empty;
    [Reactive] private string _ignoredText = string.Empty;
    [Reactive] private string _changeView = string.Empty;
    [Reactive] private string _componentsText = string.Empty;
    [Reactive] private string _rawSpecText = string.Empty;
    [Reactive] private string _validationMessage = string.Empty;

    private void EnterEditMode()
    {
        IsReadOnly = false;
        IsEditable = true;
        CanEnterEditMode = false;
        ValidationMessage = string.Empty;
    }

    public StreamSpecRecord BuildWorkingSpec()
    {
        return new StreamSpecRecord
        {
            Stream = Stream.Trim(),
            Name = Name.Trim(),
            Parent = string.IsNullOrWhiteSpace(Parent) ? "none" : Parent.Trim(),
            Type = Type.Trim(),
            Owner = Owner.Trim(),
            ParentView = ParentView.Trim(),
            Options = Options.Trim(),
            Description = Description.TrimEnd(),
            PathsText = PathsText.Trim(),
            RemappedText = RemappedText.Trim(),
            IgnoredText = IgnoredText.Trim(),
            ChangeView = ChangeView.Trim(),
            ComponentsText = ComponentsText.Trim(),
            RawSpecText = RawSpecText
        };
    }

    protected override async Task<bool> ValidateAsync()
    {
        if (IsReadOnly)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(Stream) || !Stream.Trim().StartsWith("//", StringComparison.Ordinal))
        {
            ValidationMessage = "Stream must start with // (example: //Depot/dev).";
            await _notificationService.NotifyWarning(ValidationMessage, "Stream Spec");
            return false;
        }

        if (string.IsNullOrWhiteSpace(Type))
        {
            ValidationMessage = "Type is required.";
            await _notificationService.NotifyWarning(ValidationMessage, "Stream Spec");
            return false;
        }

        bool isMainline = string.Equals(Type.Trim(), "mainline", StringComparison.OrdinalIgnoreCase);
        if (isMainline)
        {
            if (!string.Equals(Parent.Trim(), "none", StringComparison.OrdinalIgnoreCase))
            {
                ValidationMessage = "Mainline streams must use Parent = none.";
                await _notificationService.NotifyWarning(ValidationMessage, "Stream Spec");
                return false;
            }
        }
        else if (string.IsNullOrWhiteSpace(Parent) || string.Equals(Parent.Trim(), "none", StringComparison.OrdinalIgnoreCase))
        {
            ValidationMessage = "Non-mainline streams require a parent stream.";
            await _notificationService.NotifyWarning(ValidationMessage, "Stream Spec");
            return false;
        }

        if (string.IsNullOrWhiteSpace(PathsText))
        {
            ValidationMessage = "At least one Paths line is required.";
            await _notificationService.NotifyWarning(ValidationMessage, "Stream Spec");
            return false;
        }

        ValidationMessage = string.Empty;
        return true;
    }
}
