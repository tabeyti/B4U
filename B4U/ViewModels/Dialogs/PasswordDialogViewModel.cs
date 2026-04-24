using B4U.Services.Base;
using B4U.ViewModels.Dialogs.Base;
using ReactiveUI.SourceGenerators;
using Serilog;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs
{
    /// <summary>
    /// View model for password authentication dialog.
    /// Used when Perforce commands fail due to invalid or expired passwords.
    /// </summary>
    public partial class PasswordDialogViewModel : DialogViewModelBase
    {
        /// <summary>
        /// The username for context (read-only display).
        /// </summary>
        [Reactive] private string _username = string.Empty;

        /// <summary>
        /// The client workspace for context (read-only display).
        /// </summary>
        [Reactive] private string _client = string.Empty;

        /// <summary>
        /// The P4PORT we are connected to.
        /// </summary>
        [Reactive] private string _port = string.Empty;

        /// <summary>
        /// The password entered by the user (masked in UI).
        /// </summary>
        [Reactive] private string _password = string.Empty;

        /// <summary>
        /// Whether to save the password to the connection.
        /// </summary>
        [Reactive] private bool _savePassword = true;

        /// <summary>
        /// Validation error message to display.
        /// </summary>
        [Reactive] private string? _validationError;

        /// <summary>
        /// Message to display to the user explaining why authentication is needed.
        /// </summary>
        [Reactive] private string _message = "Your Perforce password is required to continue.";

        public PasswordDialogViewModel(ILogger logger, INotificationService notificationService)
            : base(logger, notificationService)
        {
        }

        protected override Task<bool> ValidateAsync()
        {
            ValidationError = null;

            if (string.IsNullOrWhiteSpace(Password))
            {
                ValidationError = "Password is required";
                _logger.Debug("Password validation failed: empty password");
                return Task.FromResult(false);
            }

            _logger.Debug("Password validation passed");
            return Task.FromResult(true);
        }

        protected override async Task<bool> OnOKAsync()
        {
            // Clear any previous validation errors
            ValidationError = null;

            // Validate before proceeding
            if (!await ValidateAsync())
            {
                return false;
            }

            _logger.Information("Password dialog confirmed for user: {User}, client: {Client}", Username, Client);
            return await base.OnOKAsync();
        }
    }
}
