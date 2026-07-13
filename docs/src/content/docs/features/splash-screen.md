# Splash Screen

B4U presents a lightweight, code-driven startup animation while the main application initializes. `SplashScreenControl` owns the visual composition and `SplashScreenAnimator` applies the timeline with a single dispatcher timer.

The sequence introduces the B4U logo and title, reveals the bold `SUBMIT` wordmark, then briefly shows the secondary `(you must acquit)` line before rotating and collapsing it into the final fade. The default timeline lasts six seconds and hides the splash control when complete.

Timing constants live in `SplashAnimationSettings`. The animator updates existing transforms in place so the frame loop does not construct animations or allocate replacement visual trees. New splash elements must be declared by the control and passed into the animator explicitly.
