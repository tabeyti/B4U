using Avalonia;
using Avalonia.Headless;
using B4U.Perforce.Native;
using ReactiveUI.Avalonia;
using ReactiveUI.Builder;
using System.Runtime.CompilerServices;

[assembly: AvaloniaTestApplication(typeof(B4U.Tests.TestAppBuilder))]

namespace B4U.Tests;

public sealed class TestApp : Application
{
    public override void Initialize()
    {
    }
}

public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<TestApp>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions())
            .UseReactiveUI(_ => { });
    }
}

/// <summary>
/// Ensures ReactiveUI is initialized before any tests run.
/// Required because xunit v3 may run tests before the AvaloniaTestApplication is set up.
/// </summary>
internal static class ReactiveUIInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        PerforceNativeLibraryResolver.Register();

        // Initialize ReactiveUI using the builder pattern
        RxAppBuilder.CreateReactiveUIBuilder()
            .WithCoreServices()
            .BuildApp();
    }
}
