using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Styling;
using AvaloniaEdit;
using AvaloniaEdit.TextMate;
using Semi.Avalonia;
using Serilog;
using TextMateSharp.Grammars;
using static AvaloniaEdit.TextMate.TextMate;

namespace B4U.ShaderWorkbench;

/// <summary>AvaloniaEdit source editor configured for live GLSL editing.</summary>
public sealed partial class ShaderCodeEditor : UserControl
{
    public static readonly StyledProperty<string> SourceTextProperty = AvaloniaProperty.Register<ShaderCodeEditor, string>(
        nameof(SourceText),
        string.Empty,
        defaultBindingMode: BindingMode.TwoWay);

    private readonly RegistryOptions _registryOptions = new(ThemeName.DarkPlus);
    private readonly Serilog.ILogger _logger = Log.ForContext<ShaderCodeEditor>();
    private Installation? _textMateInstallation;
    private bool _isSynchronizingText;

    public ShaderCodeEditor()
    {
        InitializeComponent();
        PART_Editor.Options.EnableHyperlinks = true;
        PART_Editor.Options.RequireControlModifierForHyperlinkClick = true;
        PART_Editor.TextArea.RightClickMovesCaret = true;
    }

    public string SourceText
    {
        get => GetValue(SourceTextProperty);
        set => SetValue(SourceTextProperty, value);
    }

    /// <summary>Gets the hosted AvaloniaEdit control.</summary>
    public TextEditor Editor => PART_Editor;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (PART_Editor is null || change.Property != SourceTextProperty || _isSynchronizingText || PART_Editor.Text == SourceText) return;
        _logger.Debug("SourceText property changed. SourceLength={SourceLength} EditorLength={EditorLength} Attached={Attached}", SourceText?.Length ?? 0, PART_Editor.Text?.Length ?? 0, VisualRoot is not null);
        SynchronizeEditorFromSource();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _logger.Information("Editor surface attaching. SourceLength={SourceLength} EditorLength={EditorLength}", SourceText?.Length ?? 0, PART_Editor.Text?.Length ?? 0);
        ActualThemeVariantChanged += OnActualThemeVariantChanged;
        _textMateInstallation ??= PART_Editor.InstallTextMate(_registryOptions);
        string? glslScope = _registryOptions.GetScopeByExtension(".glsl");
        string scope = glslScope
            ?? _registryOptions.GetScopeByExtension(".c")
            ?? "source.c";
        _textMateInstallation.SetGrammar(scope);
        ApplyTextMateTheme();
        SynchronizeEditorFromSource();
        PART_Editor.TextChanged += OnEditorTextChanged;
        _logger.Information("Editor surface attached and synchronized. SourceLength={SourceLength} EditorLength={EditorLength} DocumentLength={DocumentLength} Scope={Scope}", SourceText?.Length ?? 0, PART_Editor.Text?.Length ?? 0, PART_Editor.Document?.TextLength ?? 0, scope);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        PART_Editor.TextChanged -= OnEditorTextChanged;
        ActualThemeVariantChanged -= OnActualThemeVariantChanged;
        _textMateInstallation?.Dispose();
        _textMateInstallation = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnEditorTextChanged(object? sender, EventArgs e)
    {
        if (_isSynchronizingText || SourceText == PART_Editor.Text) return;
        _logger.Debug("Editor text changed. SourceLength={SourceLength} EditorLength={EditorLength}", SourceText?.Length ?? 0, PART_Editor.Text?.Length ?? 0);
        _isSynchronizingText = true;
        SetCurrentValue(SourceTextProperty, PART_Editor.Text ?? string.Empty);
        _isSynchronizingText = false;
    }

    private void SynchronizeEditorFromSource()
    {
        if (PART_Editor.Text == SourceText) return;
        _isSynchronizingText = true;
        PART_Editor.Text = SourceText ?? string.Empty;
        _isSynchronizingText = false;
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs e) => ApplyTextMateTheme();

    private void ApplyTextMateTheme()
    {
        if (_textMateInstallation is null) return;
        bool isLight = Equals(ActualThemeVariant, ThemeVariant.Light)
            || Equals(ActualThemeVariant, ThemeVariant.Default)
            || Equals(ActualThemeVariant, SemiTheme.Desert);
        _textMateInstallation.SetTheme(_registryOptions.LoadTheme(isLight ? ThemeName.LightPlus : ThemeName.DarkPlus));
    }
}
