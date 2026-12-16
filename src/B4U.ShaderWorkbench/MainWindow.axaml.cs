using Avalonia.Controls;
using Avalonia.Threading;
using Serilog;

namespace B4U.ShaderWorkbench;

public sealed partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel = new(
        new AvaloniaWorkbenchThemeService(),
        new ShaderPresetExporter(),
        new WorkbenchShellService());
    public MainWindow()
    {
        InitializeComponent();
        DataContext = _viewModel;
        Log.ForContext<MainWindow>().Information("MainWindow DataContext assigned. ViewModelSourceLength={SourceLength}", _viewModel.Source.Length);
        Dispatcher.UIThread.Post(
            () => Log.ForContext<MainWindow>().Information(
                "Post-bind editor state. ViewModelSourceLength={ViewModelLength} SourceTextLength={SourceTextLength} EditorLength={EditorLength} DocumentLength={DocumentLength}",
                _viewModel.Source.Length,
                SourceEditor.SourceText?.Length ?? 0,
                SourceEditor.Editor.Text?.Length ?? 0,
                SourceEditor.Editor.Document?.TextLength ?? 0),
            DispatcherPriority.Loaded);
    }
}
