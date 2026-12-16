using B4U.Services.Base;
using ReactiveUI.SourceGenerators;
using Serilog;
using System;
using System.Threading.Tasks;

namespace B4U.ViewModels.Dialogs.Base
{
    /// <summary>
    /// Base view model for simple input dialogs requesting text from the user.
    /// </summary>
    public partial class InputDialogViewModel : DialogViewModelBase
    {
        /// <summary>
        /// The dialog title.
        /// </summary>
        [Reactive] private string _title = "Input";

        /// <summary>
        /// The prompt message asking for input.
        /// </summary>
        [Reactive] private string _prompt = string.Empty;

        /// <summary>
        /// The current input value.
        /// </summary>
        [Reactive] private string _value = string.Empty;

        /// <summary>
        /// Optional placeholder text for the input field.
        /// </summary>
        [Reactive] private string? _placeholder;

        /// <summary>
        /// Whether the input is required (prevents OK if empty).
        /// </summary>
        [Reactive] private bool _isRequired = true;

        /// <summary>
        /// Maximum length for the input value.
        /// </summary>
        [Reactive] private int? _maxLength;

        /// <summary>
        /// Whether the input should be treated as a password (masked).
        /// </summary>
        [Reactive] private bool _isPassword = false;

        /// <summary>
        /// Validation error message to display.
        /// </summary>
        [Reactive] private string? _validationError;

        public InputDialogViewModel(Serilog.ILogger logger, INotificationService notificationService) 
            : base(logger, notificationService)
        {
        }

        public InputDialogViewModel(string prompt, string title, Serilog.ILogger logger, INotificationService notificationService)
            : this(logger, notificationService)
        {
            Prompt = prompt;
            Title = title;
        }

        protected override Task<bool> ValidateAsync()
        {
            ValidationError = null;

            // Check required validation
            if (IsRequired && string.IsNullOrWhiteSpace(Value))
            {
                ValidationError = "This field is required.";
                return Task.FromResult(false);
            }

            // Check max length
            if (MaxLength.HasValue && Value?.Length > MaxLength.Value)
            {
                ValidationError = $"Maximum length is {MaxLength.Value} characters.";
                return Task.FromResult(false);
            }

            // Call custom validation
            return ValidateValueAsync(Value);
        }

        /// <summary>
        /// Override this method to provide custom validation logic for the input value.
        /// </summary>
        /// <param name="value">The current input value</param>
        /// <returns>True if validation passes, false otherwise</returns>
        protected virtual Task<bool> ValidateValueAsync(string? value)
        {
            return Task.FromResult(true);
        }
    }
}
