using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using System.Windows.Input;

namespace B4U.Controls.CodeEditor;

public partial class CodeEditorToolBar : UserControl
{
    public static readonly StyledProperty<object?> LeadingContentProperty =
        AvaloniaProperty.Register<CodeEditorToolBar, object?>(nameof(LeadingContent));

    public static readonly StyledProperty<bool> WordWrapProperty =
        AvaloniaProperty.Register<CodeEditorToolBar, bool>(nameof(WordWrap));

    public static readonly StyledProperty<int> EditorFontSizeProperty =
        AvaloniaProperty.Register<CodeEditorToolBar, int>(nameof(EditorFontSize), 12);

    public static readonly StyledProperty<bool> CanOpenSnapshotProperty =
        AvaloniaProperty.Register<CodeEditorToolBar, bool>(nameof(CanOpenSnapshot));

    public static readonly StyledProperty<ICommand?> OpenSnapshotCommandProperty =
        AvaloniaProperty.Register<CodeEditorToolBar, ICommand?>(nameof(OpenSnapshotCommand));

    public static readonly StyledProperty<ICommand?> PreviousCommandProperty =
        AvaloniaProperty.Register<CodeEditorToolBar, ICommand?>(nameof(PreviousCommand));

    public static readonly StyledProperty<ICommand?> NextCommandProperty =
        AvaloniaProperty.Register<CodeEditorToolBar, ICommand?>(nameof(NextCommand));

    public static readonly StyledProperty<ICommand?> CopyCommandProperty =
        AvaloniaProperty.Register<CodeEditorToolBar, ICommand?>(nameof(CopyCommand));

    public static readonly StyledProperty<ICommand?> RefreshCommandProperty =
        AvaloniaProperty.Register<CodeEditorToolBar, ICommand?>(nameof(RefreshCommand));

    public static readonly StyledProperty<string> StatusPrefixProperty =
        AvaloniaProperty.Register<CodeEditorToolBar, string>(nameof(StatusPrefix), string.Empty);

    public static readonly StyledProperty<string> StatusTextProperty =
        AvaloniaProperty.Register<CodeEditorToolBar, string>(nameof(StatusText), string.Empty);

    public static readonly StyledProperty<string> StatusTooltipProperty =
        AvaloniaProperty.Register<CodeEditorToolBar, string>(nameof(StatusTooltip), string.Empty);

    public CodeEditorToolBar()
    {
        InitializeComponent();
    }

    public object? LeadingContent
    {
        get => GetValue(LeadingContentProperty);
        set => SetValue(LeadingContentProperty, value);
    }

    public bool WordWrap
    {
        get => GetValue(WordWrapProperty);
        set => SetValue(WordWrapProperty, value);
    }

    public int EditorFontSize
    {
        get => GetValue(EditorFontSizeProperty);
        set => SetValue(EditorFontSizeProperty, value);
    }

    public bool CanOpenSnapshot
    {
        get => GetValue(CanOpenSnapshotProperty);
        set => SetValue(CanOpenSnapshotProperty, value);
    }

    public ICommand? OpenSnapshotCommand
    {
        get => GetValue(OpenSnapshotCommandProperty);
        set => SetValue(OpenSnapshotCommandProperty, value);
    }

    public ICommand? PreviousCommand
    {
        get => GetValue(PreviousCommandProperty);
        set => SetValue(PreviousCommandProperty, value);
    }

    public ICommand? NextCommand
    {
        get => GetValue(NextCommandProperty);
        set => SetValue(NextCommandProperty, value);
    }

    public ICommand? CopyCommand
    {
        get => GetValue(CopyCommandProperty);
        set => SetValue(CopyCommandProperty, value);
    }

    public ICommand? RefreshCommand
    {
        get => GetValue(RefreshCommandProperty);
        set => SetValue(RefreshCommandProperty, value);
    }

    public string StatusPrefix
    {
        get => GetValue(StatusPrefixProperty);
        set => SetValue(StatusPrefixProperty, value);
    }

    public string StatusText
    {
        get => GetValue(StatusTextProperty);
        set => SetValue(StatusTextProperty, value);
    }

    public string StatusTooltip
    {
        get => GetValue(StatusTooltipProperty);
        set => SetValue(StatusTooltipProperty, value);
    }
}
