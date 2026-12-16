using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using B4U.Animations;

namespace B4U.Controls;

public partial class SplashScreenControl : UserControl
{
    private readonly SplashScreenAnimator animator;

    public SplashScreenControl()
    {
        InitializeComponent();
        animator = new SplashScreenAnimator(
            RootPanel,
            LogoImage,
            [LetterB, Letter4, LetterU, WordSubmit],
            WordAcquit,
            SplashAnimationSettings.Default);
    }

    public async Task StartSplashAnimationAsync(CancellationToken cancellationToken = default)
    {
        IsVisible = true;
        await animator.PlayAsync(cancellationToken);
        IsVisible = false;
    }
}
