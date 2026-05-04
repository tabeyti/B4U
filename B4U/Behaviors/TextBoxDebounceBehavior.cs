using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.Xaml.Interactivity;
using System;
using System.Reactive.Linq;
using System.Reactive.Subjects;

namespace B4U.Behaviors;

/// <summary>
/// Behavior that debounces TextBox text changes before updating the bound property.
/// </summary>
public class TextBoxDebounceBehavior : Behavior<TextBox>
{
    private IDisposable? _subscription;
    private IDisposable? _externalSubscription;
    private readonly Subject<string> _textSubject = new();
    private bool _isUpdatingFromExternal;

    /// <summary>
    /// The debounce delay in milliseconds. Default is 500ms.
    /// </summary>
    public static readonly StyledProperty<int> DelayMillisecondsProperty =
        AvaloniaProperty.Register<TextBoxDebounceBehavior, int>(nameof(DelayMilliseconds), 500);

    public int DelayMilliseconds
    {
        get => GetValue(DelayMillisecondsProperty);
        set => SetValue(DelayMillisecondsProperty, value);
    }

    /// <summary>
    /// The debounced text value that gets updated after the delay.
    /// Bind this to your ViewModel property instead of binding Text directly.
    /// </summary>
    public static readonly StyledProperty<string> DebouncedTextProperty =
        AvaloniaProperty.Register<TextBoxDebounceBehavior, string>(nameof(DebouncedText), string.Empty,
            defaultBindingMode: Avalonia.Data.BindingMode.TwoWay);

    public string DebouncedText
    {
        get => GetValue(DebouncedTextProperty);
        set => SetValue(DebouncedTextProperty, value);
    }

    protected override void OnAttached()
    {
        base.OnAttached();

        if (AssociatedObject is null)
            return;

        // Initialize TextBox with current debounced value
        AssociatedObject.Text = DebouncedText;

        // Subscribe to text changes and debounce them
        _subscription = _textSubject
            .Throttle(TimeSpan.FromMilliseconds(DelayMilliseconds))
            .Subscribe(text =>
            {
                Dispatcher.UIThread.Post(() => DebouncedText = text);
            });

        // Listen for text changes from the TextBox
        AssociatedObject.TextChanged += OnTextChanged;

        // Listen for DebouncedText changes from the ViewModel (external updates)
        _externalSubscription = this.GetObservable(DebouncedTextProperty).Subscribe(text =>
        {
            if (AssociatedObject?.Text != text && !_isUpdatingFromExternal)
            {
                _isUpdatingFromExternal = true;
                AssociatedObject!.Text = text;
                _isUpdatingFromExternal = false;
            }
        });
    }

    protected override void OnDetaching()
    {
        base.OnDetaching();

        if (AssociatedObject is not null)
        {
            AssociatedObject.TextChanged -= OnTextChanged;
        }

        _subscription?.Dispose();
        _subscription = null;
        _externalSubscription?.Dispose();
        _externalSubscription = null;
    }

    private void OnTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (AssociatedObject is not null && !_isUpdatingFromExternal)
        {
            _textSubject.OnNext(AssociatedObject.Text ?? string.Empty);
        }
    }
}
