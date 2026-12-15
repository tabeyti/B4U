namespace B4U.Common;

/// <summary>
/// App-owned semantic layout variable resource keys.
/// Each key maps to a <c>StaticResource</c> alias in <c>Styles/AppVariableResources.axaml</c>
/// which delegates to the underlying Semi.Avalonia layout tokens.
/// Use with <see cref="ThemeResourceResolver.ResolveDouble"/> in C# code-behind,
/// or <c>{DynamicResource AppVar.*}</c> in XAML.
/// </summary>
public static class AppVarKeys
{
    /// <summary>Minimum width of standard dialog actions.</summary>
    public const string DialogActionMinWidth = "AppVar.Dialog.ActionMinWidth";
    /// <summary>Insets for full-width dialog footers.</summary>
    public const string DialogActionInset = "AppVar.Dialog.ActionInset";
    /// <summary>Gap below a dialog heading or form section.</summary>
    public const string DialogSectionGap = "AppVar.Dialog.SectionGap";
    /// <summary>Gap before dialog actions.</summary>
    public const string DialogActionGap = "AppVar.Dialog.ActionGap";
    /// <summary>Maximum width for a single filter field.</summary>
    public const string WorkspaceFilterWidth = "AppVar.Workspace.FilterWidth";
    /// <summary>Width of a short filter in a wrapping toolbar.</summary>
    public const string WorkspaceShortFilterWidth = "AppVar.Workspace.ShortFilterWidth";
    /// <summary>Width of a descriptive filter in a wrapping toolbar.</summary>
    public const string WorkspaceLongFilterWidth = "AppVar.Workspace.LongFilterWidth";

    /// <summary>Reserve room above an empty file list for column headers.</summary>
    public const string WorkspaceFileHintInset = "AppVar.Workspace.FileHintInset";

    /// <summary>Square corners for contiguous surfaces.</summary>
    public const string CornerRadiusNone = "AppVar.CornerRadius.None";

    // ── Font Sizes ───────────────────────────────────────────────────
    public const string FontSizeSmall = "AppVar.FontSize.Small";
    public const string FontSizeRegular = "AppVar.FontSize.Regular";
    public const string FontSizeH6 = "AppVar.FontSize.H6";
    public const string FontSizeH5 = "AppVar.FontSize.H5";
    public const string FontSizeH4 = "AppVar.FontSize.H4";
    public const string FontSizeH3 = "AppVar.FontSize.H3";
    public const string FontSizeH2 = "AppVar.FontSize.H2";
    public const string FontSizeH1 = "AppVar.FontSize.H1";
    public const string FontSizeDisplay2 = "AppVar.FontSize.Display2";
    public const string FontSizeDisplay1 = "AppVar.FontSize.Display1";

    // Markdown typography
    public const string MarkdownFontSizeH1 = "AppVar.Markdown.FontSize.H1";
    public const string MarkdownFontSizeH2 = "AppVar.Markdown.FontSize.H2";
    public const string MarkdownFontSizeH3 = "AppVar.Markdown.FontSize.H3";
    public const string MarkdownFontSizeH4 = "AppVar.Markdown.FontSize.H4";
    public const string MarkdownMarginH1 = "AppVar.Markdown.Margin.H1";
    public const string MarkdownMarginHeading = "AppVar.Markdown.Margin.Heading";

    // ── Font Weights ─────────────────────────────────────────────────
    public const string FontWeightLight = "AppVar.FontWeight.Light";
    public const string FontWeightRegular = "AppVar.FontWeight.Regular";
    public const string FontWeightBold = "AppVar.FontWeight.Bold";

    // ── Spacing (Double) ─────────────────────────────────────────────
    public const string SpacingNone = "AppVar.Spacing.None";
    public const string SpacingSuperTight = "AppVar.Spacing.SuperTight";
    public const string SpacingExtraTight = "AppVar.Spacing.ExtraTight";
    public const string SpacingTight = "AppVar.Spacing.Tight";
    public const string SpacingBaseTight = "AppVar.Spacing.BaseTight";
    public const string SpacingBase = "AppVar.Spacing.Base";
    public const string SpacingBaseLoose = "AppVar.Spacing.BaseLoose";
    public const string SpacingLoose = "AppVar.Spacing.Loose";
    public const string SpacingExtraLoose = "AppVar.Spacing.ExtraLoose";
    public const string SpacingSuperLoose = "AppVar.Spacing.SuperLoose";

    // ── Thickness (Thickness) ────────────────────────────────────────
    public const string ThicknessNone = "AppVar.Thickness.None";
    public const string ThicknessSuperTight = "AppVar.Thickness.SuperTight";
    public const string ThicknessExtraTight = "AppVar.Thickness.ExtraTight";
    public const string ThicknessTight = "AppVar.Thickness.Tight";
    public const string ThicknessBaseTight = "AppVar.Thickness.BaseTight";
    public const string ThicknessBase = "AppVar.Thickness.Base";
    public const string ThicknessBaseLoose = "AppVar.Thickness.BaseLoose";
    public const string ThicknessLoose = "AppVar.Thickness.Loose";
    public const string ThicknessExtraLoose = "AppVar.Thickness.ExtraLoose";
    public const string ThicknessSuperLoose = "AppVar.Thickness.SuperLoose";

    // ── Border Radius (CornerRadius) ─────────────────────────────────
    public const string BorderRadiusExtraSmall = "AppVar.BorderRadius.ExtraSmall";
    public const string BorderRadiusSmall = "AppVar.BorderRadius.Small";
    public const string BorderRadiusMedium = "AppVar.BorderRadius.Medium";
    public const string BorderRadiusLarge = "AppVar.BorderRadius.Large";
    public const string BorderRadiusFull = "AppVar.BorderRadius.Full";

    // ── Border Radius Spacing (Double — single-axis radius) ────────
    public const string BorderRadiusSpacingExtraSmall = "AppVar.BorderRadiusSpacing.ExtraSmall";
    public const string BorderRadiusSpacingSmall = "AppVar.BorderRadiusSpacing.Small";
    public const string BorderRadiusSpacingMedium = "AppVar.BorderRadiusSpacing.Medium";
    public const string BorderRadiusSpacingLarge = "AppVar.BorderRadiusSpacing.Large";
    public const string BorderRadiusSpacingFull = "AppVar.BorderRadiusSpacing.Full";

    // ── Border Spacing / Width ───────────────────────────────────────
    public const string BorderSpacingNone = "AppVar.BorderSpacing.None";
    public const string BorderSpacingControl = "AppVar.BorderSpacing.Control";
    public const string BorderSpacingControlFocus = "AppVar.BorderSpacing.ControlFocus";
    public const string BorderThicknessNone = "AppVar.BorderThickness.None";
    public const string BorderThicknessControl = "AppVar.BorderThickness.Control";
    public const string BorderThicknessControlFocus = "AppVar.BorderThickness.ControlFocus";

    // ── Icon Sizes (Double) ──────────────────────────────────────────
    public const string IconSizeExtraSmall = "AppVar.IconSize.ExtraSmall";
    public const string IconSizeSmall = "AppVar.IconSize.Small";
    public const string IconSizeMedium = "AppVar.IconSize.Medium";
    public const string IconSizeLarge = "AppVar.IconSize.Large";
    public const string IconSizeExtraLarge = "AppVar.IconSize.ExtraLarge";

    // ── Control Heights (Double) ─────────────────────────────────────
    public const string ControlHeightSmall = "AppVar.ControlHeight.Small";
    public const string ControlHeightDefault = "AppVar.ControlHeight.Default";
    public const string ControlHeightLarge = "AppVar.ControlHeight.Large";
    /// <summary>Insets for section headers and pagination bars.</summary>
    public const string WorkspaceBarPadding = "AppVar.Workspace.BarPadding";
    /// <summary>Outer spacing for the main path bar.</summary>
    public const string WorkspacePathPadding = "AppVar.Workspace.PathPadding";
    /// <summary>Insets for multi-row workspace filters.</summary>
    public const string WorkspaceFilterPadding = "AppVar.Workspace.FilterPadding";

    /// <summary>Indent applied to changes inside a local group.</summary>
    public const string PendingGroupIndent = "AppVar.Pending.GroupIndent";
    /// <summary>Changelist padding with space for a flush selection mark.</summary>
    public const string PendingRowInset = "AppVar.Pending.RowInset";
    /// <summary>Minimum space for the change identifier and default star.</summary>
    public const string PendingChangeIdMinWidth = "AppVar.Pending.ChangeIdMinWidth";

    // Dock chrome layout
    /// <summary>Inset shared by selected and inactive bottom tabs.</summary>
    public const string DockTabPadding = "AppVar.Dock.TabPadding";
    /// <summary>Vertical inset for the active dock header marker.</summary>
    public const string DockFocusMarkMargin = "AppVar.Dock.FocusMarkMargin";
    public const string DockToolTabSpacing = "AppVar.Dock.ToolTabSpacing";
    public const string DockPinnedToolTabPadding = "AppVar.Dock.PinnedToolTabPadding";
    public const string DockToolChromeHeaderMargin = "AppVar.Dock.ToolChrome.HeaderMargin";
    public const string DockToolChromeIconMargin = "AppVar.Dock.ToolChrome.IconMargin";
    public const string DockToolChromeMenuIconMargin = "AppVar.Dock.ToolChrome.MenuIconMargin";
    public const string DockToolChromeTitleMargin = "AppVar.Dock.ToolChrome.TitleMargin";
    public const string DockToolChromeDividerThickness = "AppVar.Dock.ToolChrome.DividerThickness";
    public const string DockToolChromeBottomBorderThickness = "AppVar.Dock.ToolChrome.BottomBorderThickness";
    public const string DockToolChromeGripHeight = "AppVar.Dock.ToolChrome.GripHeight";
    public const string DockToolChromeGripMargin = "AppVar.Dock.ToolChrome.GripMargin";
    public const string DockToolChromeButtonMargin = "AppVar.Dock.ToolChrome.ButtonMargin";
    public const string DockToolChromeButtonPadding = "AppVar.Dock.ToolChrome.ButtonPadding";
    public const string DockToolChromeButtonSize = "AppVar.Dock.ToolChrome.ButtonSize";
    public const string DockToolChromeMaxHeight = "AppVar.Dock.ToolChrome.MaxHeight";
    public const string DockToolChromePinButtonMaxWidth = "AppVar.Dock.ToolChrome.PinButtonMaxWidth";
    public const string DockToolChromeTopCornerRadius = "AppVar.Dock.ToolChrome.TopCornerRadius";
    public const string DockToolChromeSquareCornerRadius = "AppVar.Dock.ToolChrome.SquareCornerRadius";
    public const string DockToolChromeContentCornerRadius = "AppVar.Dock.ToolChrome.ContentCornerRadius";
    public const string DockToolTabStripItemBottomCornerRadius = "AppVar.Dock.ToolTabStripItem.BottomCornerRadius";
    public const string DockToolTabStripItemActiveBorderThickness = "AppVar.Dock.ToolTabStripItem.ActiveBorderThickness";
    /// <summary>Selection edge below an active document tab.</summary>
    public const string DockDocumentTabStripItemSelectedEdge = "AppVar.Dock.DocumentTabStripItem.SelectedEdge";
    public const string DockDocumentTabStripItemTopCornerRadius = "AppVar.Dock.DocumentTabStripItem.TopCornerRadius";
}
