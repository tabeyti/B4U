using System;
using System.Threading;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Splat;
using B4U.Services.Base;

namespace B4U.Controls;

/// <summary>
/// Reusable control that displays a user avatar (from Gravatar or fallback) next to a
/// clickable username link. Designed for use in code review participants, comment authors,
/// activity feeds, and anywhere a user reference appears.
/// </summary>
public partial class UserLinkControl : UserControl
{
    private const double DefaultEffectiveFontSize = 12d;

    private CancellationTokenSource? _avatarCts;

    public static readonly DirectProperty<UserLinkControl, string?> UsernameProperty =
        AvaloniaProperty.RegisterDirect<UserLinkControl, string?>(
            nameof(Username),
            o => o.Username,
            (o, v) => o.Username = v);

    public static readonly DirectProperty<UserLinkControl, string?> EmailProperty =
        AvaloniaProperty.RegisterDirect<UserLinkControl, string?>(
            nameof(Email),
            o => o.Email,
            (o, v) => o.Email = v);

    public static readonly DirectProperty<UserLinkControl, ICommand?> CommandProperty =
        AvaloniaProperty.RegisterDirect<UserLinkControl, ICommand?>(
            nameof(Command),
            o => o.Command,
            (o, v) => o.Command = v);

    public static readonly StyledProperty<double> AvatarSizeProperty =
        AvaloniaProperty.Register<UserLinkControl, double>(nameof(AvatarSize), 20);

    public static readonly StyledProperty<bool> ShowAvatarProperty =
        AvaloniaProperty.Register<UserLinkControl, bool>(nameof(ShowAvatar), true);

    public static readonly StyledProperty<double> SpacingProperty =
        AvaloniaProperty.Register<UserLinkControl, double>(nameof(Spacing), 6);

    public static readonly StyledProperty<bool> ShowBadgeProperty =
        AvaloniaProperty.Register<UserLinkControl, bool>(nameof(ShowBadge), false);

    public static readonly StyledProperty<string?> BadgeHeaderProperty =
        AvaloniaProperty.Register<UserLinkControl, string?>(nameof(BadgeHeader));

    public static readonly StyledProperty<bool> BadgeDotProperty =
        AvaloniaProperty.Register<UserLinkControl, bool>(nameof(BadgeDot), false);

    public static readonly DirectProperty<UserLinkControl, Bitmap?> AvatarBitmapProperty =
        AvaloniaProperty.RegisterDirect<UserLinkControl, Bitmap?>(
            nameof(AvatarBitmap),
            o => o.AvatarBitmap);

    public static readonly DirectProperty<UserLinkControl, double> EffectiveFontSizeProperty =
        AvaloniaProperty.RegisterDirect<UserLinkControl, double>(
            nameof(EffectiveFontSize),
            o => o.EffectiveFontSize);

    private string? _username;
    private string? _email;
    private ICommand? _command;
    private Bitmap? _avatarBitmap;
    private double _effectiveFontSize = DefaultEffectiveFontSize;

    public string? Username
    {
        get => _username;
        set
        {
            if (SetAndRaise(UsernameProperty, ref _username, value))
            {
                LoadAvatarAsync();
            }
        }
    }

    public string? Email
    {
        get => _email;
        set
        {
            if (SetAndRaise(EmailProperty, ref _email, value))
            {
                LoadAvatarAsync();
            }
        }
    }

    public ICommand? Command
    {
        get => _command;
        set => SetAndRaise(CommandProperty, ref _command, value);
    }

    public double AvatarSize
    {
        get => GetValue(AvatarSizeProperty);
        set => SetValue(AvatarSizeProperty, value);
    }

    public bool ShowAvatar
    {
        get => GetValue(ShowAvatarProperty);
        set => SetValue(ShowAvatarProperty, value);
    }

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    public bool ShowBadge
    {
        get => GetValue(ShowBadgeProperty);
        set => SetValue(ShowBadgeProperty, value);
    }

    public string? BadgeHeader
    {
        get => GetValue(BadgeHeaderProperty);
        set => SetValue(BadgeHeaderProperty, value);
    }

    public bool BadgeDot
    {
        get => GetValue(BadgeDotProperty);
        set => SetValue(BadgeDotProperty, value);
    }

    public Bitmap? AvatarBitmap
    {
        get => _avatarBitmap;
        private set => SetAndRaise(AvatarBitmapProperty, ref _avatarBitmap, value);
    }

    public double EffectiveFontSize
    {
        get => _effectiveFontSize;
        private set => SetAndRaise(EffectiveFontSizeProperty, ref _effectiveFontSize, value);
    }

    public UserLinkControl()
    {
        InitializeComponent();
        UpdateEffectiveFontSize();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == FontSizeProperty)
        {
            UpdateEffectiveFontSize();
        }
    }

    private void UpdateEffectiveFontSize()
    {
        EffectiveFontSize = FontSize > 0 && !double.IsNaN(FontSize) && !double.IsInfinity(FontSize)
            ? FontSize
            : DefaultEffectiveFontSize;
    }

    private async void LoadAvatarAsync()
    {
        _avatarCts?.Cancel();

        if (string.IsNullOrEmpty(_username) || !ShowAvatar)
        {
            AvatarBitmap = null;
            return;
        }

        var avatarService = Locator.Current.GetService<IUserAvatarService>();
        if (avatarService == null)
        {
            AvatarBitmap = null;
            return;
        }

        _avatarCts = new CancellationTokenSource();
        CancellationToken token = _avatarCts.Token;

        try
        {
            int size = (int)Math.Max(AvatarSize * 2, 32);
            Bitmap bitmap = await avatarService.GetAvatarAsync(_email, _username, fullName: null, size: size, cancellationToken: token);

            if (!token.IsCancellationRequested)
            {
                AvatarBitmap = bitmap;
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when username changes rapidly
        }
        catch
        {
            AvatarBitmap = null;
        }
    }
}
