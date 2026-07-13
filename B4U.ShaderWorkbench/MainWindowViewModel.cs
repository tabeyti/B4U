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
    private readonly Serilog.ILogger _logger = Log.ForContext<MainWindowViewModel>();
    private ShaderFile? _selectedShader;
    private string _source = string.Empty;
    private string _status = "Select a shader";
    private double _previewHeight = 118;
    private PreviewModeOption _selectedPreviewMode;

    public MainWindowViewModel(IWorkbenchThemeService themeService)
    {
        _themeService = themeService;
        ReloadCommand = new WorkbenchCommand(Reload);
        SaveCommand = new WorkbenchCommand(Save);
        ExportPresetCommand = new WorkbenchCommand(ExportPreset);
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
        string assetsPath = Path.Combine(RepositoryRoot, "B4U", "Assets");
        foreach (string path in Directory.EnumerateFiles(assetsPath, "*.glsl").OrderBy(Path.GetFileName))
        {
            Shaders.Add(new ShaderFile(Path.GetFileNameWithoutExtension(path), path));
        }
        SelectedShader = Shaders.FirstOrDefault(shader => shader.Name.Equals("ethereal", StringComparison.OrdinalIgnoreCase)) ?? Shaders.FirstOrDefault();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public string RepositoryRoot { get; }
    public ObservableCollection<ShaderFile> Shaders { get; } = [];
    public ObservableCollection<ShaderUniformViewModel> Uniforms { get; } = [];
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
    public ShaderFile? SelectedShader
    {
        get => _selectedShader;
        set
        {
            if (ReferenceEquals(_selectedShader, value)) return;
            _selectedShader = value;
            Notify();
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
        string path = Path.ChangeExtension(SelectedShader.Path, ".b4u-preset.json");
        StringBuilder json = new();
        json.AppendLine("{");
        json.AppendLine($"  \"shader\": \"{SelectedShader.Name}\",");
        json.AppendLine($"  \"previewHeight\": {PreviewHeight:0.##},");
        json.AppendLine("  \"uniforms\": {");
        for (int index = 0; index < Uniforms.Count; index++)
        {
            ShaderUniformViewModel uniform = Uniforms[index];
            json.Append($"    \"{uniform.Name}\": {uniform.Value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)}");
            json.AppendLine(index == Uniforms.Count - 1 ? string.Empty : ",");
        }
        json.AppendLine("  }");
        json.AppendLine("}");
        File.WriteAllText(path, json.ToString(), new UTF8Encoding(false));
        Status = $"Exported {Path.GetFileName(path)}";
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
        Notify(nameof(Uniforms));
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

internal sealed class WorkbenchCommand(Action execute) : ICommand
{
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => execute();
}
