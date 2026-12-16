using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using AvaloniaEdit;
using AvaloniaEdit.TextMate;
using System;
using System.Collections.Generic;
using TextMateSharp.Grammars;
using static AvaloniaEdit.TextMate.TextMate;

namespace B4U.Controls.CodeEditor;

public partial class CodeEditorSurface : UserControl
{
    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<CodeEditorSurface, string>(nameof(Text), string.Empty);

    public static readonly StyledProperty<string> LanguageExtensionProperty =
        AvaloniaProperty.Register<CodeEditorSurface, string>(nameof(LanguageExtension), string.Empty);

    public static readonly StyledProperty<bool> WordWrapProperty =
        AvaloniaProperty.Register<CodeEditorSurface, bool>(nameof(WordWrap));

    public static readonly StyledProperty<bool> IsReadOnlyProperty =
        AvaloniaProperty.Register<CodeEditorSurface, bool>(nameof(IsReadOnly), true);

    public static readonly StyledProperty<bool> ShowLineNumbersProperty =
        AvaloniaProperty.Register<CodeEditorSurface, bool>(nameof(ShowLineNumbers));

    private readonly RegistryOptions _registryOptions = new(ThemeName.DarkPlus);
    private readonly CodeEditorResourceScope _resourceScope = new();
    private readonly List<ICodeEditorDecorationInstaller> _decorationInstallers = [];

    private Installation? _textMateInstallation;
    private bool _suppressEditorTextSync;

    public CodeEditorSurface()
    {
        InitializeComponent();

        if (Design.IsDesignMode)
        {
            return;
        }

        PART_Editor.Options.EnableHyperlinks = true;
        PART_Editor.Options.RequireControlModifierForHyperlinkClick = true;
        PART_Editor.TextArea.RightClickMovesCaret = true;
        _textMateInstallation = PART_Editor.InstallTextMate(_registryOptions);
        ApplyTextMateTheme();
        SyncEditorProperties();
        UpdateGrammar();
        ActualThemeVariantChanged += OnActualThemeVariantChanged;
    }

    public TextEditor Editor => PART_Editor;

    /// <summary>
    /// Registers a disposable resource that should be released when the editor surface detaches.
    /// </summary>
    public void TrackResource(IDisposable resource) => _resourceScope.Add(resource);

    /// <summary>
    /// Gets or sets the logical navigator used by future code-review style surfaces.
    /// </summary>
    public ICodeEditorNavigator? Navigator { get; set; }

    /// <summary>
    /// Registers an editor decoration installer for the lifetime of this surface.
    /// </summary>
    public IDisposable RegisterDecorationInstaller(ICodeEditorDecorationInstaller installer)
    {
        _decorationInstallers.Add(installer);
        if (!Design.IsDesignMode)
        {
            installer.Install(PART_Editor);
        }

        return new DecorationRegistration(this, installer);
    }

    public string Text
    {
        get => GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string LanguageExtension
    {
        get => GetValue(LanguageExtensionProperty);
        set => SetValue(LanguageExtensionProperty, value);
    }

    public bool WordWrap
    {
        get => GetValue(WordWrapProperty);
        set => SetValue(WordWrapProperty, value);
    }

    public bool IsReadOnly
    {
        get => GetValue(IsReadOnlyProperty);
        set => SetValue(IsReadOnlyProperty, value);
    }

    public bool ShowLineNumbers
    {
        get => GetValue(ShowLineNumbersProperty);
        set => SetValue(ShowLineNumbersProperty, value);
    }

    public void RenderText(string text, string languageExtension, bool preserveViewport, int? targetLine = null)
    {
        if (Design.IsDesignMode)
        {
            Text = text;
            LanguageExtension = languageExtension;
            return;
        }

        if (PART_Editor is null)
        {
            return;
        }

        EditorViewportState viewportState = EditorViewportState.Capture(PART_Editor);
        SetCurrentValue(TextProperty, text ?? string.Empty);
        SetCurrentValue(LanguageExtensionProperty, languageExtension ?? string.Empty);

        if (targetLine.HasValue && PART_Editor.Document != null)
        {
            int requestedLine = targetLine.Value;
            if (requestedLine > 0)
            {
                ScrollToLine(EditorViewportState.ClampTargetLine(PART_Editor.Document, requestedLine));
                return;
            }

            PART_Editor.TextArea.Caret.Position = new TextViewPosition(0, 1);
            PART_Editor.ScrollToHome();
            return;
        }

        if (preserveViewport)
        {
            EditorViewportState.Restore(PART_Editor, viewportState);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (PART_Editor is null)
        {
            return;
        }

        if (change.Property == TextProperty)
        {
            if (_suppressEditorTextSync || PART_Editor.Text == Text)
            {
                return;
            }

            _suppressEditorTextSync = true;
            PART_Editor.Text = Text ?? string.Empty;
            _suppressEditorTextSync = false;
            return;
        }

        if (change.Property == ContextMenuProperty)
        {
            PART_Editor.ContextMenu = ContextMenu;
            return;
        }

        if (change.Property == LanguageExtensionProperty)
        {
            UpdateGrammar();
            return;
        }

        if (change.Property == WordWrapProperty)
        {
            PART_Editor.WordWrap = WordWrap;
            return;
        }

        if (change.Property == IsReadOnlyProperty)
        {
            PART_Editor.IsReadOnly = IsReadOnly;
            return;
        }

        if (change.Property == ShowLineNumbersProperty)
        {
            PART_Editor.ShowLineNumbers = ShowLineNumbers;
            return;
        }

        if (change.Property == FontSizeProperty)
        {
            PART_Editor.FontSize = FontSize;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        if (Design.IsDesignMode)
        {
            return;
        }

        if (_textMateInstallation is null)
        {
            _textMateInstallation = PART_Editor.InstallTextMate(_registryOptions);
            ApplyTextMateTheme();
            UpdateGrammar();
        }

        ActualThemeVariantChanged -= OnActualThemeVariantChanged;
        ActualThemeVariantChanged += OnActualThemeVariantChanged;

        for (int i = 0; i < _decorationInstallers.Count; i++)
        {
            _decorationInstallers[i].Install(PART_Editor);
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ActualThemeVariantChanged -= OnActualThemeVariantChanged;

        for (int i = 0; i < _decorationInstallers.Count; i++)
        {
            _decorationInstallers[i].Uninstall(PART_Editor);
        }

        _textMateInstallation?.Dispose();
        _textMateInstallation = null;
        _resourceScope.Dispose();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnActualThemeVariantChanged(object? sender, EventArgs args)
    {
        ApplyTextMateTheme();
    }

    private void ApplyTextMateTheme()
    {
        if (_textMateInstallation is null)
        {
            return;
        }

        ThemeName themeName = CodeEditorThemeResolver.ResolveTextMateTheme(ActualThemeVariant);
        _textMateInstallation.SetTheme(_registryOptions.LoadTheme(themeName));
    }

    private void SyncEditorProperties()
    {
        PART_Editor.WordWrap = WordWrap;
        PART_Editor.IsReadOnly = IsReadOnly;
        PART_Editor.ShowLineNumbers = ShowLineNumbers;
        PART_Editor.FontSize = FontSize;
        PART_Editor.Text = Text ?? string.Empty;
        PART_Editor.Options.EnableHyperlinks = true;
        PART_Editor.Options.RequireControlModifierForHyperlinkClick = true;
        PART_Editor.TextArea.RightClickMovesCaret = true;
        PART_Editor.ContextMenu = ContextMenu;
    }

    private void UpdateGrammar()
    {
        if (_textMateInstallation is null)
        {
            return;
        }

        string scope = TextMateGrammarResolver.ResolveScope(_registryOptions, LanguageExtension);
        _textMateInstallation.SetGrammar(scope);
    }

    private void ScrollToLine(int lineNumber)
    {
        if (PART_Editor.Document == null)
        {
            return;
        }

        int clampedLine = EditorViewportState.ClampTargetLine(PART_Editor.Document, lineNumber);
        if (clampedLine <= 0)
        {
            return;
        }

        PART_Editor.TextArea.Caret.Position = new TextViewPosition(clampedLine, 1);
        PART_Editor.ScrollTo(clampedLine, 1);
        PART_Editor.TextArea.ClearSelection();
    }

    private void UnregisterDecorationInstaller(ICodeEditorDecorationInstaller installer)
    {
        if (_decorationInstallers.Remove(installer) && !Design.IsDesignMode)
        {
            installer.Uninstall(PART_Editor);
        }
    }

    private sealed class DecorationRegistration : IDisposable
    {
        private CodeEditorSurface? _owner;
        private readonly ICodeEditorDecorationInstaller _installer;

        public DecorationRegistration(CodeEditorSurface owner, ICodeEditorDecorationInstaller installer)
        {
            _owner = owner;
            _installer = installer;
        }

        public void Dispose()
        {
            CodeEditorSurface? owner = _owner;
            if (owner is null)
            {
                return;
            }

            _owner = null;
            owner.UnregisterDecorationInstaller(_installer);
        }
    }
}
