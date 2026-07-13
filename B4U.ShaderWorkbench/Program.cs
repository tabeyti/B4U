using Avalonia;
using SkiaSharp;

namespace B4U.ShaderWorkbench;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Contains("--validate", StringComparer.OrdinalIgnoreCase))
        {
            Environment.ExitCode = ValidateShaders();
            return;
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithInterFont()
        .LogToTrace();

    private static int ValidateShaders()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "B4U.slnx"))) directory = directory.Parent;
        if (directory is null)
        {
            Console.Error.WriteLine("Could not locate B4U repository root.");
            return 2;
        }

        int failures = 0;
        foreach (string path in Directory.EnumerateFiles(Path.Combine(directory.FullName, "B4U", "Assets"), "*.glsl").OrderBy(Path.GetFileName))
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
