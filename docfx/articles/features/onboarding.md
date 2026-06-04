# Onboarding

B4U shows onboarding automatically when the current onboarding content version has not been completed or skipped.

On startup, onboarding is a one-shot flow for each content version:

- Finishing onboarding records the current version as completed.
- Skipping onboarding records the current version as skipped.
- Closing or light-dismissing the dialog is treated as skipping the current version.
- The dialog can still be opened manually from the header help action.
- `OnboardingSettings.ShowOnStartup` is a force-next-startup override, not a recurring preference.

The Perforce connection step is required before moving into setup steps that depend on an active connection or before finishing the wizard. Users can still dismiss onboarding without an active connection so B4U does not trap offline, exploratory, or technically blocked startup sessions in a recurring modal.
