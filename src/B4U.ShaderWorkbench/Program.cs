using Avalonia;
using Optris.Icons.Avalonia;
using Optris.Icons.Avalonia.MaterialDesign;
using SkiaSharp;

namespace B4U.ShaderWorkbench;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Contains("--validate", StringComparer.OrdinalIgnoreCase))
        {
            string[] requestedShaders = args
                .Where(argument => !argument.Equals("--validate", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            Environment.ExitCode = ValidateShaders(requestedShaders);
            return;
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        IconProvider.Current.Register<MaterialDesignIconProvider>();

        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
    }

    private static int ValidateShaders(IReadOnlyCollection<string> requestedShaders)
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "B4U.slnx"))) directory = directory.Parent;
        if (directory is null)
        {
            Console.Error.WriteLine("Could not locate B4U repository root.");
            return 2;
        }

        int failures = 0;
        string assetsDirectory = Path.Combine(directory.FullName, "shaders");
        foreach (string requested in requestedShaders)
        {
            if (Directory.EnumerateFiles(assetsDirectory, "*.glsl")
                .Any(path => Path.GetFileName(path).Equals(requested, StringComparison.OrdinalIgnoreCase))) continue;
            Console.Error.WriteLine($"Shader asset not found: {requested}");
            return 2;
        }

        IEnumerable<string> paths = Directory
            .EnumerateFiles(assetsDirectory, "*.glsl")
            .Where(path => requestedShaders.Count == 0
                || requestedShaders.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
            .OrderBy(Path.GetFileName);
        foreach (string path in paths)
        {
            using SKRuntimeEffect? effect = SKRuntimeEffect.CreateShader(ShaderSourceAdapter.ToSkSl(File.ReadAllText(path)), out string? errors);
            if (effect is null)
            {
                failures++;
                string summary = errors?.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "unknown error";
                Console.Error.WriteLine($"FAIL {Path.GetFileName(path)}: {summary}");
            }
            else
            {
                Console.WriteLine($"PASS {Path.GetFileName(path)}");
            }
        }

        return failures == 0 ? 0 : 1;
    }
}
