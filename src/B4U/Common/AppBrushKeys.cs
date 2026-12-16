namespace B4U.Common;

/// <summary>
/// App-owned semantic brush resource keys.
/// Each key maps to a <c>StaticResource</c> alias in the theme override dictionaries
/// (<c>Styles/Tokens/{Dark,Light,HighContrast}Overrides.axaml</c>).
/// Use with <see cref="ThemeResourceResolver.ResolveBrush"/> in C# code-behind,
/// or <c>{DynamicResource AppBrush.*}</c> in XAML.
/// </summary>
public static class AppBrushKeys
{
    // ── Surface ──────────────────────────────────────────────────────
    public const string SurfaceBase = "AppBrush.Surface.Base";
    public const string SurfacePrimary = "AppBrush.Surface.Primary";
    public const string SurfaceSecondary = "AppBrush.Surface.Secondary";
    public const string SurfaceTertiary = "AppBrush.Surface.Tertiary";
    public const string SurfaceRaised = "AppBrush.Surface.Raised";
    public const string SurfaceSunken = "AppBrush.Surface.Sunken";
    public const string SurfaceSubtle = "AppBrush.Surface.Subtle";
    public const string SurfaceOverlay = "AppBrush.Surface.Overlay";
    public const string SurfaceAiHeader = "AppBrush.Surface.AI.Header";
    public const string SurfaceAiGeneral = "AppBrush.Surface.AI.General";
    public const string SurfaceAppPrimary = "AppBrush.Surface.AppPrimary";
    public const string SurfaceAppPrimaryPalette0 = "AppBrush.Surface.AppPrimary.Palette0";
    public const string SurfaceAppPrimaryPalette1 = "AppBrush.Surface.AppPrimary.Palette1";
    public const string SurfaceAppPrimaryPalette2 = "AppBrush.Surface.AppPrimary.Palette2";
    public const string SurfaceAppPrimaryPalette3 = "AppBrush.Surface.AppPrimary.Palette3";
    public const string SurfaceAppPrimaryPalette4 = "AppBrush.Surface.AppPrimary.Palette4";

    // ── Border ───────────────────────────────────────────────────────
    public const string BorderDefault = "AppBrush.Border.Default";
    public const string BorderSubtle = "AppBrush.Border.Subtle";
    public const string BorderSubtleExtra = "AppBrush.Border.SubtleExtra";
    public const string BorderStrong = "AppBrush.Border.Strong";
    public const string BorderEmphasis = "AppBrush.Border.Emphasis";
    public const string BorderEmphasisSubtle = "AppBrush.Border.Emphasis.Subtle";
    public const string BorderDockActiveHighlight = "AppBrush.Dock.ActiveBorderHighlight";
    public const string Separator = "AppBrush.Separator";

    // ── Accent ───────────────────────────────────────────────────────
    public const string AccentPrimary = "AppBrush.Accent.Primary";
    public const string AccentPrimaryLight = "AppBrush.Accent.PrimaryLight";
    public const string AccentPrimaryActive = "AppBrush.Accent.PrimaryActive";
    public const string AccentForeground = "AppBrush.Accent.Foreground";
    public const string AccentInteractive = "AppBrush.Accent.Interactive";
    public const string AccentSubtle = "AppBrush.Accent.Subtle";
    public const string AccentSecondary = "AppBrush.Accent.Secondary";
    public const string AccentSecondaryLight = "AppBrush.Accent.SecondaryLight";
    public const string AccentSecondaryActive = "AppBrush.Accent.SecondaryActive";

    // ── Text ─────────────────────────────────────────────────────────
    /// <summary>Neutral high-contrast foreground for tool titles and navigation glyphs.</summary>
    public const string TextNeutral = "AppBrush.Text.Neutral";
    public const string TextPrimary = "AppBrush.Text.Primary";
    public const string TextSecondary = "AppBrush.Text.Secondary";
    public const string TextTertiary = "AppBrush.Text.Tertiary";
    public const string TextSubtle = "AppBrush.Text.Subtle";
    public const string TextDisabled = "AppBrush.Text.Disabled";
    public const string TextInverse = "AppBrush.Text.Inverse";

    // ── Status ───────────────────────────────────────────────────────
    public const string Success = "AppBrush.Success";
    public const string SuccessSubtle = "AppBrush.Success.Subtle";
    public const string Warning = "AppBrush.Warning";
    public const string WarningSubtle = "AppBrush.Warning.Subtle";
    public const string Danger = "AppBrush.Danger";
    public const string DangerSubtle = "AppBrush.Danger.Subtle";
    public const string Info = "AppBrush.Info";
    public const string InfoSubtle = "AppBrush.Info.Subtle";
    public const string DiagnosticsActive = "AppBrush.Diagnostics.Active";
    public const string DiagnosticsActiveSubtle = "AppBrush.Diagnostics.Active.Subtle";
    public const string StatusShelved = "AppBrush.Status.Shelved";
    public const string StatusOutOfDate = "AppBrush.Status.OutOfDate";
    public const string StatusNeedsResolve = "AppBrush.Status.NeedsResolve";
    public const string ReviewFileRead = "AppBrush.Review.FileRead";
    public const string DiffInsertedBackground = "AppBrush.Diff.Inserted.Background";
    public const string DiffDeletedBackground = "AppBrush.Diff.Deleted.Background";

    // ── Fill ─────────────────────────────────────────────────────────
    public const string FillSubtle = "AppBrush.Fill.Subtle";

    // ── Interaction ──────────────────────────────────────────────────
    public const string InteractionSecondary = "AppBrush.Interaction.Secondary";
    public const string InteractionSecondaryPointerOver = "AppBrush.Interaction.Secondary.PointerOver";

    // ── Nav ──────────────────────────────────────────────────────────
    public const string NavRowAlternate = "AppBrush.Nav.Row.Alternate";
    public const string NavStatusCheckedOut = "AppBrush.Nav.Status.CheckedOut";
    public const string NavStatusOutOfDate = "AppBrush.Nav.Status.OutOfDate";
    public const string NavStatusNeedsResolve = "AppBrush.Nav.Status.NeedsResolve";

    // ── Entity ───────────────────────────────────────────────────────
    public const string EntityAccount = "AppBrush.Entity.Account";
    public const string EntityWorkspace = "AppBrush.Entity.Workspace";
    public const string EntityTime = "AppBrush.Entity.Time";
}
