using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace B4U.Animations;

internal sealed class SplashScreenAnimator
{
    private readonly Panel rootPanel;
    private readonly Image logoImage;
    private readonly TextBlock[] letters;
    private readonly SplashAnimationSettings settings;
    private readonly Rotate3DTransform logoRotation;
    private readonly ScaleTransform logoScale;
    private readonly ScaleTransform[] letterScales;

    public SplashScreenAnimator(
        Panel rootPanel,
        Image logoImage,
        TextBlock[] letters,
        SplashAnimationSettings settings)
    {
        this.rootPanel = rootPanel;
        this.logoImage = logoImage;
        this.letters = letters;
        this.settings = settings;
        logoRotation = GetTransform<Rotate3DTransform>(logoImage, 0);
        logoScale = GetTransform<ScaleTransform>(logoImage, 1);
        letterScales = new ScaleTransform[letters.Length];

        for (int i = 0; i < letters.Length; i++)
        {
            letterScales[i] = GetTransform<ScaleTransform>(letters[i], 0);
        }
    }

    public Task PlayAsync(CancellationToken cancellationToken)
    {
        ResetVisualState();

        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Stopwatch stopwatch = Stopwatch.StartNew();
        DispatcherTimer timer = new() { Interval = settings.FrameInterval };
        CancellationTokenRegistration cancellationRegistration = default;

        timer.Tick += OnTick;

        if (cancellationToken.CanBeCanceled)
        {
            cancellationRegistration = cancellationToken.Register(
                () => Dispatcher.UIThread.Post(Cancel));
        }

        timer.Start();
        return completion.Task;

        void OnTick(object? sender, EventArgs e)
        {
            TimeSpan elapsed = stopwatch.Elapsed;
            double progress = Clamp01(elapsed.TotalMilliseconds / settings.TotalDuration.TotalMilliseconds);

            ApplyRoot(progress);
            ApplyLogo(elapsed, progress);
            ApplyLetters(elapsed);

            if (elapsed >= settings.TotalDuration)
            {
                timer.Stop();
                cancellationRegistration.Dispose();
                rootPanel.IsVisible = false;
                completion.TrySetResult();
            }
        }

        void Cancel()
        {
            timer.Stop();
            completion.TrySetCanceled(cancellationToken);
        }
    }

    private void ResetVisualState()
    {
        rootPanel.IsVisible = true;
        rootPanel.Opacity = 0;
        logoImage.Opacity = 1;
        logoRotation.AngleY = 0;
        logoScale.ScaleX = 0;
        logoScale.ScaleY = 0;

        for (int i = 0; i < letters.Length; i++)
        {
            letters[i].Opacity = 0;
            letterScales[i].ScaleX = 1;
            letterScales[i].ScaleY = 1;
        }
    }

    private void ApplyRoot(double progress)
    {
        if (progress <= settings.RootFadeInCue)
        {
            rootPanel.Opacity = Interpolate(0, 1, QuadraticEaseInOut(progress / settings.RootFadeInCue));
            return;
        }

        if (progress < settings.RootFadeOutCue)
        {
            rootPanel.Opacity = 1;
            return;
        }

        rootPanel.Opacity = Interpolate(
            1,
            0,
            QuadraticEaseInOut((progress - settings.RootFadeOutCue) / (1 - settings.RootFadeOutCue)));
    }

    private void ApplyLogo(TimeSpan elapsed, double progress)
    {
        if (progress <= settings.LogoEnterEndCue)
        {
            double value = Interpolate(0, 1, QuadraticEaseInOut(progress / settings.LogoEnterEndCue));
            logoScale.ScaleX = value;
            logoScale.ScaleY = value;
            logoImage.Opacity = 1;
        }
        else if (progress < settings.LogoExitStartCue)
        {
            logoScale.ScaleX = 1;
            logoScale.ScaleY = 1;
            logoImage.Opacity = 1;
        }
        else if (progress < settings.LogoCollapseCue)
        {
            double segmentProgress = QuadraticEaseInOut(
                (progress - settings.LogoExitStartCue) / (settings.LogoCollapseCue - settings.LogoExitStartCue));
            logoScale.ScaleX = Interpolate(1, settings.LogoCollapsedScaleX, segmentProgress);
            logoScale.ScaleY = Interpolate(1, settings.LogoCollapsedScaleY, segmentProgress);
            logoImage.Opacity = 1;
        }
        else
        {
            double segmentProgress = QuadraticEaseInOut(
                (progress - settings.LogoCollapseCue) / (1 - settings.LogoCollapseCue));
            logoScale.ScaleX = Interpolate(settings.LogoCollapsedScaleX, settings.LogoExitScaleX, segmentProgress);
            logoScale.ScaleY = Interpolate(settings.LogoCollapsedScaleY, settings.LogoExitScaleY, segmentProgress);
            logoImage.Opacity = Interpolate(1, 0, segmentProgress);
        }

        double spinProgress = Clamp01(elapsed.TotalMilliseconds / settings.LogoSpinDuration.TotalMilliseconds);
        logoRotation.AngleY = Interpolate(0, settings.LogoSpinDegrees, QuadraticEaseOut(spinProgress));
    }

    private void ApplyLetters(TimeSpan elapsed)
    {
        for (int i = 0; i < letters.Length; i++)
        {
            TimeSpan start = settings.TextBaseDelay + (settings.TextStagger * i);
            double progress = Clamp01((elapsed - start).TotalMilliseconds / settings.TextDuration.TotalMilliseconds);
            TextBlock letter = letters[i];
            ScaleTransform scale = letterScales[i];

            if (elapsed < start)
            {
                letter.Opacity = 0;
                scale.ScaleX = 1;
                scale.ScaleY = 1;
                continue;
            }

            if (progress <= settings.TextFadeInCue)
            {
                letter.Opacity = Interpolate(0, 1, QuarticEaseOut(progress / settings.TextFadeInCue));
                scale.ScaleX = 1;
                scale.ScaleY = 1;
            }
            else if (progress < settings.TextHoldCue)
            {
                letter.Opacity = 1;
                scale.ScaleX = 1;
                scale.ScaleY = 1;
            }
            else if (progress < settings.TextCollapseCue)
            {
                double segmentProgress = QuarticEaseOut(
                    (progress - settings.TextHoldCue) / (settings.TextCollapseCue - settings.TextHoldCue));
                letter.Opacity = Interpolate(1, 0, segmentProgress);
                scale.ScaleX = Interpolate(1, settings.TextExitScaleX, segmentProgress);
                scale.ScaleY = Interpolate(1, settings.TextExitScaleY, segmentProgress);
            }
            else
            {
                letter.Opacity = 0;
                scale.ScaleX = settings.TextExitScaleX;
                scale.ScaleY = settings.TextExitScaleY;
            }
        }
    }

    private static TTransform GetTransform<TTransform>(Control control, int index)
        where TTransform : Transform
    {
        if (control.RenderTransform is TransformGroup group &&
            group.Children.Count > index &&
            group.Children[index] is TTransform transform)
        {
            return transform;
        }

        throw new InvalidOperationException(
            $"{control.Name} must define {typeof(TTransform).Name} at transform index {index}.");
    }

    private static double Interpolate(double start, double end, double progress)
    {
        return start + ((end - start) * Clamp01(progress));
    }

    private static double QuadraticEaseInOut(double value)
    {
        double t = Clamp01(value);
        return t < 0.5
            ? 2 * t * t
            : 1 - (Math.Pow(-2 * t + 2, 2) / 2);
    }

    private static double QuadraticEaseOut(double value)
    {
        double t = Clamp01(value);
        return 1 - ((1 - t) * (1 - t));
    }

    private static double QuarticEaseOut(double value)
    {
        double t = Clamp01(value);
        return 1 - Math.Pow(1 - t, 4);
    }

    private static double Clamp01(double value)
    {
        return Math.Clamp(value, 0, 1);
    }
}
