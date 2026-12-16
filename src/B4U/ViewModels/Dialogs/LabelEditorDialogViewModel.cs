using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs;

/// <summary>
/// Dialog view model for creating, editing, and cloning Perforce labels.
/// </summary>
public partial class LabelEditorDialogViewModel : DialogViewModelBase
{
    private readonly string _currentUser;
    private readonly LabelEditorMode _mode;

    [Reactive] private string _labelName = string.Empty;
    [Reactive] private string _owner = string.Empty;
    [Reactive] private string _description = string.Empty;
    [Reactive] private bool _isAutomatic;
    [Reactive] private string _revision = string.Empty;
    [Reactive] private bool _isLocked;
    [Reactive] private bool _isAutoreload;
    [Reactive] private string _serverId = string.Empty;
    [Reactive] private string _viewText = string.Empty;
    [Reactive] private string _validationMessage = string.Empty;

    public bool IsCreateMode => _mode == LabelEditorMode.Create;
    public bool IsEditMode => _mode == LabelEditorMode.Edit;
    public bool IsCloneMode => _mode == LabelEditorMode.Clone;
    public bool IsLabelNameReadOnly => IsEditMode;
    public bool IsStatic
    {
        get => !IsAutomatic;
        set => IsAutomatic = !value;
    }
    public string ModeTitle => IsEditMode ? "Edit Label" : IsCloneMode ? "Clone Label" : "Create Label";
    public string PrimaryActionText => IsEditMode ? "Save" : "Create";

    public LabelEditorDialogViewModel(
        ILogger logger,
        INotificationService notificationService,
        string currentUser,
        LabelEditorMode mode,
        LabelSpecRecord? initialSpec = null)
        : base(logger, notificationService)
    {
        _currentUser = currentUser;
        _mode = mode;

        if (initialSpec is not null)
        {
            LabelName = initialSpec.Label;
            Owner = initialSpec.Owner;
            Description = initialSpec.Description;
            Revision = initialSpec.Revision;
            IsAutomatic = !string.IsNullOrWhiteSpace(initialSpec.Revision);
            ServerId = initialSpec.ServerId;
            ViewText = initialSpec.ViewText;
            IsLocked = initialSpec.Options.Contains("locked", StringComparison.OrdinalIgnoreCase)
                && !initialSpec.Options.Contains("unlocked", StringComparison.OrdinalIgnoreCase);
            IsAutoreload = initialSpec.Options.Contains("autoreload", StringComparison.OrdinalIgnoreCase)
                && !initialSpec.Options.Contains("noautoreload", StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            Owner = currentUser;
            ViewText = "//...";
        }

        this.WhenAnyValue(x => x.IsAutomatic)
            .Subscribe(_ => this.RaisePropertyChanged(nameof(IsStatic)));
    }

    public LabelSpecRecord BuildSpec()
    {
        string effectiveRevision = IsAutomatic ? Revision.Trim() : string.Empty;
        return new LabelSpecRecord
        {
            Label = LabelName.Trim(),
            Owner = Owner.Trim(),
            Description = Description.TrimEnd(),
            Options = $"{(IsLocked ? "locked" : "unlocked")} {(IsAutoreload ? "autoreload" : "noautoreload")}",
            Revision = effectiveRevision,
            ServerId = ServerId.Trim(),
            ViewText = NormalizeViewText(ViewText)
        };
    }

    protected override async Task<bool> ValidateAsync()
    {
        ValidationMessage = string.Empty;

        string trimmedName = LabelName.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            ValidationMessage = "Label name is required.";
            await _notificationService.NotifyWarning(ValidationMessage);
            return false;
        }

        if (trimmedName.Contains('/') || trimmedName.Contains('\\') || trimmedName.Any(char.IsWhiteSpace))
        {
            ValidationMessage = "Label name cannot contain whitespace or path separators.";
            await _notificationService.NotifyWarning(ValidationMessage);
            return false;
        }

        if (!IsAutomatic && !string.IsNullOrWhiteSpace(Revision))
        {
            ValidationMessage = "Static labels cannot include a revision. Switch to Automatic to set one.";
            await _notificationService.NotifyWarning(ValidationMessage);
            return false;
        }

        IReadOnlyList<string> viewLines = ViewText
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (viewLines.Count == 0)
        {
            ValidationMessage = "At least one label view line is required.";
            await _notificationService.NotifyWarning(ValidationMessage);
            return false;
        }

        if (!string.IsNullOrWhiteSpace(Owner) && !string.IsNullOrWhiteSpace(_currentUser)
            && !string.Equals(Owner.Trim(), _currentUser, StringComparison.OrdinalIgnoreCase))
        {
            await _notificationService.NotifyWarning("Owner differs from current user. Perforce allows this, but verify it is intentional.");
        }

        return true;
    }

    private static string NormalizeViewText(string value)
    {
        IReadOnlyList<string> lines = value
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Join(Environment.NewLine, lines);
    }
}

public enum LabelEditorMode
{
    Create,
    Edit,
    Clone
}
