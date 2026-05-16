using Avalonia;
using Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.ReactiveUI;
using System.Windows.Input;

namespace B4U.Views.Shared;

public partial class DocumentToolShellView : UserControl
{
    public static readonly DirectProperty<DocumentToolShellView, Factory?> DocumentFactoryProperty =
        AvaloniaProperty.RegisterDirect<DocumentToolShellView, Factory?>(
            nameof(DocumentFactory),
            view => view.DocumentFactory,
            (view, value) => view.DocumentFactory = value);

    public static readonly DirectProperty<DocumentToolShellView, IRootDock?> DocumentLayoutProperty =
        AvaloniaProperty.RegisterDirect<DocumentToolShellView, IRootDock?>(
            nameof(DocumentLayout),
            view => view.DocumentLayout,
            (view, value) => view.DocumentLayout = value);

    public static readonly DirectProperty<DocumentToolShellView, ICommand?> CloseActiveDocumentCommandProperty =
        AvaloniaProperty.RegisterDirect<DocumentToolShellView, ICommand?>(
            nameof(CloseActiveDocumentCommand),
            view => view.CloseActiveDocumentCommand,
            (view, value) => view.CloseActiveDocumentCommand = value);

    private Factory? _documentFactory;
    private IRootDock? _documentLayout;
    private ICommand? _closeActiveDocumentCommand;

    public DocumentToolShellView()
    {
        InitializeComponent();
    }

    public Factory? DocumentFactory
    {
        get => _documentFactory;
        set => SetAndRaise(DocumentFactoryProperty, ref _documentFactory, value);
    }

    public IRootDock? DocumentLayout
    {
        get => _documentLayout;
        set => SetAndRaise(DocumentLayoutProperty, ref _documentLayout, value);
    }

    public ICommand? CloseActiveDocumentCommand
    {
        get => _closeActiveDocumentCommand;
        set => SetAndRaise(CloseActiveDocumentCommandProperty, ref _closeActiveDocumentCommand, value);
    }
}
