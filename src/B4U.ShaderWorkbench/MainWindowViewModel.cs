using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows.Input;
using Serilog;

namespace B4U.ShaderWorkbench;

/// <summary>Coordinates shader selection, editing, uniforms, and production export.</summary>
public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly IWorkbenchThemeService _themeService;
    private readonly IShaderPresetExporter _presetExporter;
    private readonly IWorkbenchShellService _shellService;
    private readonly Serilog.ILogger _logger = Log.ForContext<MainWindowViewModel>();
    private ShaderFile? _selectedShader;
    private string _source = string.Empty;
    private string _status = "Select a shader";
    private double _previewHeight = 118;
    private PreviewModeOption _selectedPreviewMode;

    public MainWindowViewModel(
        IWorkbenchThemeService themeService,
        IShaderPresetExporter presetExporter,
        IWorkbenchShellService shellService)
    {
        _themeService = themeService;
        _presetExporter = presetExporter;
        _shellService = shellService;
        ReloadCommand = new WorkbenchCommand(Reload);
        SaveCommand = new WorkbenchCommand(Save);
        ExportPresetCommand = new WorkbenchCommand(ExportPreset);
        RevealExportCommand = new WorkbenchCommand(RevealExport);
        ResetAllUniformsCommand = new WorkbenchCommand(ResetAllUniforms);
        RepositoryRoot = FindRepositoryRoot();
        _logger.Information("Initializing workbench ViewModel. RepositoryRoot={RepositoryRoot}", RepositoryRoot);
        ThemeOptions.Add(new WorkbenchThemeOption("Dark", WorkbenchTheme.Dark));
        ThemeOptions.Add(new WorkbenchThemeOption("Light", WorkbenchTheme.Light));
        ThemeOptions.Add(new WorkbenchThemeOption("Aquatic", WorkbenchTheme.Aquatic));
        ThemeOptions.Add(new WorkbenchThemeOption("Desert", WorkbenchTheme.Desert));
        ThemeOptions.Add(new WorkbenchThemeOption("Dusk", WorkbenchTheme.Dusk));
        ThemeOptions.Add(new WorkbenchThemeOption("Night Sky", WorkbenchTheme.NightSky));
        _selectedTheme = ThemeOptions[0];
        PreviewModes.Add(new PreviewModeOption("Top bar", ShaderPreviewMode.TopBar));
        PreviewModes.Add(new PreviewModeOption("Full canvas", ShaderPreviewMode.FullCanvas));
        _selectedPreviewMode = PreviewModes[0];
        string shadersPath = Path.Combine(RepositoryRoot, "shaders");
        foreach (string path in Directory.EnumerateFiles(shadersPath, "*.glsl").OrderBy(Path.GetFileName))
        {
            Shaders.Add(new ShaderFile(Path.GetFileNameWithoutExtension(path), path));
        }
        SelectedShader = Shaders.FirstOrDefault(shader => shader.Name.Equals("ethereal", StringComparison.OrdinalIgnoreCase)) ?? Shaders.FirstOrDefault();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public string RepositoryRoot { get; }
    public ObservableCollection<ShaderFile> Shaders { get; } = [];
    public ObservableCollection<ShaderUniformViewModel> Uniforms { get; } = [];
    public ObservableCollection<ShaderUniformGroupViewModel> UniformGroups { get; } = [];
    public ObservableCollection<WorkbenchThemeOption> ThemeOptions { get; } = [];
    public ObservableCollection<PreviewModeOption> PreviewModes { get; } = [];
    private WorkbenchThemeOption _selectedTheme;
    public WorkbenchThemeOption SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (ReferenceEquals(_selectedTheme, value)) return;
            _selectedTheme = value;
            Notify();
            _themeService.Apply(value.Theme);
            Status = $"Applied {value.Name} theme";
        }
    }
    public ICommand ReloadCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand ExportPresetCommand { get; }
    public ICommand ResetAllUniformsCommand { get; }
    /// <summary>Reveals the most recently exported handoff in the platform file manager.</summary>
    public ICommand RevealExportCommand { get; }
    /// <summary>Absolute path of the most recent export for the selected shader.</summary>
    public string? LastExportPath { get; private set; }
    /// <summary>Whether an export is available to reveal.</summary>
    public bool HasExport => !string.IsNullOrWhiteSpace(LastExportPath);
    public ShaderFile? SelectedShader
    {
        get => _selectedShader;
        set
        {
            if (ReferenceEquals(_selectedShader, value)) return;
            _selectedShader = value;
            Notify();
            LastExportPath = null;
            Notify(nameof(LastExportPath));
            Notify(nameof(HasExport));
            if (value is not null) Load(value.Path);
        }
    }
    public string Source { get => _source; set { if (_source == value) return; _source = value; Notify(); RefreshUniforms(); } }
    public string Status { get => _status; set { _status = value; Notify(); } }
    public double PreviewHeight { get => _previewHeight; set { _previewHeight = Math.Clamp(value, 48, 240); Notify(); } }
    public PreviewModeOption SelectedPreviewMode
    {
        get => _selectedPreviewMode;
        set
        {
            if (ReferenceEquals(_selectedPreviewMode, value)) return;
            _selectedPreviewMode = value;
            Notify();
            Notify(nameof(IsTopBarPreview));
            Notify(nameof(IsFullCanvasPreview));
        }
    }
    public bool IsTopBarPreview => SelectedPreviewMode.Mode == ShaderPreviewMode.TopBar;
    public bool IsFullCanvasPreview => SelectedPreviewMode.Mode == ShaderPreviewMode.FullCanvas;

    public void Reload()
    {
        if (SelectedShader is not null) Load(SelectedShader.Path);
    }

    public void Save()
    {
        if (SelectedShader is null) return;
        File.WriteAllText(SelectedShader.Path, Source, new UTF8Encoding(false));
        Status = $"Saved {Path.GetFileName(SelectedShader.Path)}";
    }

    public void ExportPreset()
    {
        if (SelectedShader is null) return;

        try
        {
            Dictionary<string, ShaderPresetUniform> uniforms = new(Uniforms.Count, StringComparer.Ordinal);
            foreach (ShaderUniformViewModel uniform in Uniforms)
            {
                uniforms.Add(
                    uniform.Name,
                    new ShaderPresetUniform(uniform.Value, uniform.DefaultValue, uniform.Minimum, uniform.Maximum, uniform.Group));
            }

            bool sourceMatchesAsset = File.Exists(SelectedShader.Path)
                && string.Equals(File.ReadAllText(SelectedShader.Path), Source, StringComparison.Ordinal);
            LastExportPath = _presetExporter.Export(new ShaderPresetRequest(
                RepositoryRoot,
                SelectedShader.Name,
                SelectedShader.Path,
                Source,
                PreviewHeight,
                SelectedPreviewMode.Name,
                SelectedTheme.Name,
                uniforms));
            Notify(nameof(LastExportPath));
            Notify(nameof(HasExport));
            Status = sourceMatchesAsset
                ? $"Exported handoff: {LastExportPath}"
                : $"Exported handoff with unsaved GLSL edits: {LastExportPath}";
            _logger.Information(
                "Exported shader handoff. Shader={Shader} Path={Path} SourceMatchesAsset={SourceMatchesAsset}",
                SelectedShader.Name,
                LastExportPath,
                sourceMatchesAsset);
        }
        catch (Exception exception)
        {
            Status = $"Export failed: {exception.Message}";
            _logger.Error(exception, "Failed to export shader handoff. Shader={Shader}", SelectedShader.Name);
        }
    }

    public void ResetAllUniforms()
    {
        foreach (ShaderUniformViewModel uniform in Uniforms)
        {
            uniform.Reset();
        }

        Status = "Reset all uniforms to source defaults";
    }

    /// <summary>Reveals the most recently exported handoff.</summary>
    public void RevealExport()
    {
        if (LastExportPath is null) return;

        try
        {
            _shellService.RevealFile(LastExportPath);
        }
        catch (Exception exception)
        {
            Status = $"Could not open export folder: {exception.Message}";
            _logger.Error(exception, "Failed to reveal exported shader handoff. Path={Path}", LastExportPath);
        }
    }

    private void Load(string path)
    {
        Source = File.ReadAllText(path);
        _logger.Information("Loaded shader source. Path={Path} Length={Length}", path, Source.Length);
        Status = $"Loaded {Path.GetFileName(path)}";
    }

    private void RefreshUniforms()
    {
        Dictionary<string, double> existing = Uniforms.ToDictionary(item => item.Name, item => item.Value);
        Uniforms.Clear();
        foreach (ShaderUniformViewModel uniform in ShaderSourceAdapter.DiscoverScalarUniforms(Source))
        {
            if (existing.TryGetValue(uniform.Name, out double value)) uniform.Value = Math.Clamp(value, uniform.Minimum, uniform.Maximum);
            Uniforms.Add(uniform);
        }
        UniformGroups.Clear();
        foreach (IGrouping<string, ShaderUniformViewModel> group in Uniforms.GroupBy(item => item.Group, StringComparer.Ordinal))
            UniformGroups.Add(new ShaderUniformGroupViewModel(group.Key, group.ToArray()));
        Notify(nameof(Uniforms));
        Notify(nameof(UniformGroups));
    }

    private void Notify([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "B4U.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? Directory.GetCurrentDirectory();
    }
}

/// <summary>A shader source file available for workbench editing.</summary>
public sealed record ShaderFile(string Name, string Path);

/// <summary>Available shader preview layouts.</summary>
public enum ShaderPreviewMode { TopBar, FullCanvas }

/// <summary>Display option for a shader preview layout.</summary>
public sealed record PreviewModeOption(string Name, ShaderPreviewMode Mode);

/// <summary>A source-ordered group of editable shader uniforms.</summary>
public sealed record ShaderUniformGroupViewModel(string Name, IReadOnlyList<ShaderUniformViewModel> Uniforms);

internal sealed class WorkbenchCommand(Action execute) : ICommand
{
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => execute();
}
