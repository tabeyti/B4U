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
    private readonly Panel _rootPanel;
    private readonly Image _logoImage;
    private readonly TextBlock[] _letters;
    private readonly TextBlock _subtext;
    private readonly SplashAnimationSettings _settings;
    private readonly Rotate3DTransform _logoRotation;
    private readonly ScaleTransform _logoScale;
    private readonly ScaleTransform[] _letterScales;
    private readonly RotateTransform _subtextRotation;
    private readonly ScaleTransform _subtextScale;

    public SplashScreenAnimator(
        Panel rootPanel,
        Image logoImage,
        TextBlock[] letters,
        TextBlock subtext,
        SplashAnimationSettings settings)
    {
        this._rootPanel = rootPanel;
        this._logoImage = logoImage;
        this._letters = letters;
        this._subtext = subtext;
        this._settings = settings;
        _logoRotation = GetTransform<Rotate3DTransform>(logoImage, 0);
        _logoScale = GetTransform<ScaleTransform>(logoImage, 1);
        _letterScales = new ScaleTransform[letters.Length];
        _subtextRotation = GetTransform<RotateTransform>(subtext, 0);
        _subtextScale = GetTransform<ScaleTransform>(subtext, 1);

        for (int i = 0; i < letters.Length; i++)
        {
            _letterScales[i] = GetTransform<ScaleTransform>(letters[i], 0);
        }
    }

    public Task PlayAsync(CancellationToken cancellationToken)
    {
        ResetVisualState();

        TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Stopwatch stopwatch = Stopwatch.StartNew();
        DispatcherTimer timer = new() { Interval = _settings.FrameInterval };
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
            double progress = Clamp01(elapsed.TotalMilliseconds / _settings.TotalDuration.TotalMilliseconds);

            ApplyRoot(progress);
            ApplyLogo(elapsed, progress);
            ApplyLetters(elapsed);
            ApplySubtext(elapsed);

            if (elapsed >= _settings.TotalDuration)
            {
                timer.Stop();
                cancellationRegistration.Dispose();
                _rootPanel.IsVisible = false;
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
        _rootPanel.IsVisible = true;
        _rootPanel.Opacity = 0;
        _logoImage.Opacity = 1;
        _logoRotation.AngleY = 0;
        _logoScale.ScaleX = 0;
        _logoScale.ScaleY = 0;

        for (int i = 0; i < _letters.Length; i++)
        {
            _letters[i].Opacity = 0;
            _letterScales[i].ScaleX = 1;
            _letterScales[i].ScaleY = 1;
        }

        _subtext.Opacity = 0;
        _subtextRotation.Angle = 0;
        _subtextScale.ScaleX = 1;
        _subtextScale.ScaleY = 1;
    }

    private void ApplyRoot(double progress)
    {
        if (progress <= _settings.RootFadeInCue)
        {
            _rootPanel.Opacity = Interpolate(0, 1, QuadraticEaseInOut(progress / _settings.RootFadeInCue));
            return;
        }

        if (progress < _settings.RootFadeOutCue)
        {
            _rootPanel.Opacity = 1;
            return;
        }

        _rootPanel.Opacity = Interpolate(
            1,
            0,
            QuadraticEaseInOut((progress - _settings.RootFadeOutCue) / (1 - _settings.RootFadeOutCue)));
    }

    private void ApplyLogo(TimeSpan elapsed, double progress)
    {
        if (progress <= _settings.LogoEnterEndCue)
        {
            double value = Interpolate(0, 1, QuadraticEaseInOut(progress / _settings.LogoEnterEndCue));
            _logoScale.ScaleX = value;
            _logoScale.ScaleY = value;
            _logoImage.Opacity = 1;
        }
        else if (progress < _settings.LogoExitStartCue)
        {
            _logoScale.ScaleX = 1;
            _logoScale.ScaleY = 1;
            _logoImage.Opacity = 1;
        }
        else if (progress < _settings.LogoCollapseCue)
        {
            double segmentProgress = QuadraticEaseInOut(
                (progress - _settings.LogoExitStartCue) / (_settings.LogoCollapseCue - _settings.LogoExitStartCue));
            _logoScale.ScaleX = Interpolate(1, _settings.LogoCollapsedScaleX, segmentProgress);
            _logoScale.ScaleY = Interpolate(1, _settings.LogoCollapsedScaleY, segmentProgress);
            _logoImage.Opacity = 1;
        }
        else
        {
            double segmentProgress = QuadraticEaseInOut(
                (progress - _settings.LogoCollapseCue) / (1 - _settings.LogoCollapseCue));
            _logoScale.ScaleX = Interpolate(_settings.LogoCollapsedScaleX, _settings.LogoExitScaleX, segmentProgress);
            _logoScale.ScaleY = Interpolate(_settings.LogoCollapsedScaleY, _settings.LogoExitScaleY, segmentProgress);
            _logoImage.Opacity = Interpolate(1, 0, segmentProgress);
        }

        double spinProgress = Clamp01(elapsed.TotalMilliseconds / _settings.LogoSpinDuration.TotalMilliseconds);
        _logoRotation.AngleY = Interpolate(0, _settings.LogoSpinDegrees, QuadraticEaseOut(spinProgress));
    }

    private void ApplyLetters(TimeSpan elapsed)
    {
        for (int i = 0; i < _letters.Length; i++)
        {
            TimeSpan start = _settings.TextBaseDelay + (_settings.TextStagger * i);
            double progress = Clamp01((elapsed - start).TotalMilliseconds / _settings.TextDuration.TotalMilliseconds);
            TextBlock letter = _letters[i];
            ScaleTransform scale = _letterScales[i];

            if (elapsed < start)
            {
                letter.Opacity = 0;
                scale.ScaleX = 1;
                scale.ScaleY = 1;
                continue;
            }

            if (progress <= _settings.TextFadeInCue)
            {
                letter.Opacity = Interpolate(0, 1, QuarticEaseOut(progress / _settings.TextFadeInCue));
                scale.ScaleX = 1;
                scale.ScaleY = 1;
            }
            else if (progress < _settings.TextHoldCue)
            {
                letter.Opacity = 1;
                scale.ScaleX = 1;
                scale.ScaleY = 1;
            }
            else if (progress < _settings.TextCollapseCue)
            {
                double segmentProgress = QuarticEaseOut(
                    (progress - _settings.TextHoldCue) / (_settings.TextCollapseCue - _settings.TextHoldCue));
                letter.Opacity = Interpolate(1, 0, segmentProgress);
                scale.ScaleX = Interpolate(1, _settings.TextExitScaleX, segmentProgress);
                scale.ScaleY = Interpolate(1, _settings.TextExitScaleY, segmentProgress);
            }
            else
            {
                letter.Opacity = 0;
                scale.ScaleX = _settings.TextExitScaleX;
                scale.ScaleY = _settings.TextExitScaleY;
            }
        }
    }

    private void ApplySubtext(TimeSpan elapsed)
    {
        TimeSpan start = GetSubtextStart();
        TimeSpan exitStart = GetSubtextExitStart();
        TimeSpan end = _settings.TotalDuration;

        if (elapsed < start || end <= start)
        {
            _subtext.Opacity = 0;
            _subtextRotation.Angle = 0;
            _subtextScale.ScaleX = 1;
            _subtextScale.ScaleY = 1;
            return;
        }

        if (elapsed < exitStart)
        {
            double visibleDuration = (exitStart - start).TotalMilliseconds;
            double progress = Clamp01((elapsed - start).TotalMilliseconds / visibleDuration);

            if (progress <= _settings.TextFadeInCue)
            {
                _subtext.Opacity = Interpolate(0, 1, QuarticEaseOut(progress / _settings.TextFadeInCue));
            }
            else if (progress < _settings.TextHoldCue)
            {
                _subtext.Opacity = 1;
            }

            _subtextRotation.Angle = 0;
            _subtextScale.ScaleX = 1;
            _subtextScale.ScaleY = 1;
            return;
        }

        double exitDuration = (end - exitStart).TotalMilliseconds;
        double exitProgress = Clamp01((elapsed - exitStart).TotalMilliseconds / exitDuration);
        double motionProgress = QuadraticEaseOut(exitProgress);

        _subtext.Opacity = Interpolate(1, 0, motionProgress);
        _subtextRotation.Angle = Interpolate(0, 1800, motionProgress);
        _subtextScale.ScaleX = Interpolate(1, 0, motionProgress);
        _subtextScale.ScaleY = Interpolate(1, 0, motionProgress);
    }

    private TimeSpan GetSubtextStart()
    {
        TimeSpan lastWordFullyVisible = _settings.TextBaseDelay

            + (TimeSpan.FromMilliseconds(_settings.TextDuration.TotalMilliseconds * _settings.TextFadeInCue));

        return lastWordFullyVisible + TimeSpan.FromMilliseconds(150);
    }

    private TimeSpan GetSubtextExitStart()
    {
        return _settings.TextBaseDelay
            + (_settings.TextStagger * (_letters.Length - 1))
            + (_settings.TextDuration - (_settings.TextDuration / 8));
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

    private static double QuadraticEaseIn(double value)
    {
        double t = Clamp01(value);
        return t * t;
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
