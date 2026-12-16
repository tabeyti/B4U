using Avalonia.Media;
using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Reactive.Linq;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs
{
    /// <summary>
    /// View model for creating or editing a change group.
    /// Provides name and color selection with validation.
    /// </summary>
    public partial class ChangeGroupDialogViewModel : DialogViewModelBase
    {
        private readonly Func<string, (bool IsValid, string ErrorMessage)>? _externalValidator;

        /// <summary>
        /// Whether this dialog is in edit mode (vs create mode).
        /// </summary>
        [Reactive] private bool _isEditMode = false;

        /// <summary>
        /// The ID of the group being edited (only set in edit mode).
        /// </summary>
        public string? GroupId { get; private set; }

        /// <summary>
        /// The name of the change group.
        /// </summary>
        [Reactive] private string _groupName = string.Empty;

        /// <summary>
        /// Optional description for the change group.
        /// </summary>
        [Reactive] private string _description = string.Empty;

        /// <summary>
        /// Whether to make this the default group for new changes.
        /// </summary>
        [Reactive] private bool _isDefault = false;

        /// <summary>
        /// The HSV color for the ColorPicker binding.
        /// </summary>
        [Reactive] private HsvColor _hsvColor = Color.Parse("#4472C4").ToHsv(); // Default blue

        /// <summary>
        /// The color associated with the group as hex string (computed from HsvColor).
        /// </summary>
        public string GroupColor => HsvColor.ToRgb().ToString();

        public ChangeGroupDialogViewModel(
            Serilog.ILogger logger,
            INotificationService notificationService,
            Func<string, (bool IsValid, string ErrorMessage)>? externalValidator = null)
            : base(logger, notificationService)
        {
            _externalValidator = externalValidator;

            // Notify GroupColor changes when HsvColor changes
            this.WhenAnyValue(x => x.HsvColor)
                .Subscribe(_ => this.RaisePropertyChanged(nameof(GroupColor)));
        }

        /// <summary>
        /// Populates the dialog with existing group data for editing.
        /// </summary>
        public void PopulateForEdit(string groupId, string groupName, string description, string borderColor)
        {
            GroupId = groupId;
            GroupName = groupName;
            Description = description;
            IsEditMode = true;

            // Parse the hex color to HsvColor
            try
            {
                HsvColor = Color.Parse(borderColor).ToHsv();
            }
            catch
            {
                // Keep default color if parsing fails
                _logger.Warning("Failed to parse border color {Color}, using default", borderColor);
            }
        }

        protected override Task<bool> ValidateAsync()
        {
            // Validate group name
            if (string.IsNullOrWhiteSpace(GroupName))
            {
                _ = _notificationService.NotifyWarning("Group name is required.");
                return Task.FromResult(false);
            }

            if (GroupName.Length > 50)
            {
                _ = _notificationService.NotifyWarning("Group name must be 50 characters or less.");
                return Task.FromResult(false);
            }

            // Check for duplicate group names via external validator (e.g., ChangeGroupsViewModel.ValidateGroupTitle)
            if (_externalValidator != null)
            {
                var (isValid, errorMessage) = _externalValidator(GroupName);
                if (!isValid)
                {
                    _ = _notificationService.NotifyWarning(errorMessage);
                    return Task.FromResult(false);
                }
            }

            _logger.Debug("Change group validation passed for: {GroupName}, Color: {GroupColor}", GroupName, GroupColor);
            return Task.FromResult(true);
        }
    }

    /// <summary>
    /// Result data returned from the CreateChangeGroupDialog.
    /// </summary>
    public class ChangeGroupDialogResult
    {
        public bool IsConfirmed { get; set; }
        public string GroupName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsDefault { get; set; }
        public string GroupColor { get; set; } = string.Empty;
    }
}
