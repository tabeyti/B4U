using System;
using System.Threading.Tasks;
using Avalonia.Threading;

namespace B4U.Tests;

/// <summary>
/// Helper for running code in Avalonia headless tests.
/// Ensures code runs on the Avalonia UI thread dispatcher.
/// </summary>
internal static class AvaloniaTestHelper
{
    /// <summary>
    /// Runs an action on the Avalonia UI thread.
    /// </summary>
    public static void Run(Action action, int timeoutMs = 30000)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            action();
        }
        else
        {
            Dispatcher.UIThread.Invoke(action);
        }
    }

    /// <summary>
    /// Runs a function on the Avalonia UI thread and returns its result.
    /// </summary>
    public static T Run<T>(Func<T> action, int timeoutMs = 30000)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            return action();
        }
        else
        {
            return Dispatcher.UIThread.Invoke(action);
        }
    }

    /// <summary>
    /// Runs an async action on the Avalonia UI thread.
    /// </summary>
    public static async Task RunAsync(Func<Task> action, int timeoutMs = 30000)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            await action();
        }
        else
        {
            await Dispatcher.UIThread.InvokeAsync(action);
        }
    }
}
