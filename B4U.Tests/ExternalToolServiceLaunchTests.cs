using B4U.Models;
using B4U.Services.ExternalTools;
using System.Diagnostics;

namespace B4U.Tests;

public sealed class ExternalToolServiceLaunchTests
{
    [Fact]
    public void CreateStartInfo_ForBackgroundTool_HidesWindowAndCapturesOutput()
    {
        var tool = new ExternalToolDefinition
        {
            Name = "Hidden",
            Application = "dotnet",
            RunInBackground = true
        };

        ProcessStartInfo startInfo = new DefaultExternalToolProcessStartInfoFactory()
            .CreateStartInfo(tool, "dotnet", "--info", string.Empty);

        Assert.False(startInfo.UseShellExecute);
        Assert.True(startInfo.CreateNoWindow);
        Assert.Equal(ProcessWindowStyle.Hidden, startInfo.WindowStyle);
        Assert.True(startInfo.RedirectStandardOutput);
        Assert.True(startInfo.RedirectStandardError);
    }

    [Fact]
    public void CreateStartInfo_ForVisibleTool_DoesNotRedirectOutput()
    {
        var tool = new ExternalToolDefinition
        {
            Name = "Visible",
            Application = "dotnet",
            RunInBackground = false,
            CloseOnCompletion = true
        };

        ProcessStartInfo startInfo = new DefaultExternalToolProcessStartInfoFactory()
            .CreateStartInfo(tool, "dotnet", "--info", string.Empty);

        Assert.False(startInfo.UseShellExecute);
        Assert.False(startInfo.CreateNoWindow);
        Assert.Equal(ProcessWindowStyle.Normal, startInfo.WindowStyle);
        Assert.False(startInfo.RedirectStandardOutput);
        Assert.False(startInfo.RedirectStandardError);
    }

    [Fact]
    public void CreateStartInfo_DefaultFactoryForPowerShellScript_WrapsScriptInPwsh()
    {
        var tool = new ExternalToolDefinition
        {
            Name = "PowerShell",
            Application = @"C:\tools\probe.ps1",
            RunInBackground = true
        };

        ProcessStartInfo startInfo = new DefaultExternalToolProcessStartInfoFactory()
            .CreateStartInfo(tool, tool.Application, "-Mode Validate", string.Empty);

        Assert.Equal("pwsh", startInfo.FileName);
        Assert.Contains("-File", startInfo.Arguments);
        Assert.Contains("probe.ps1", startInfo.Arguments);
        Assert.Contains("-Mode Validate", startInfo.Arguments);
        Assert.False(startInfo.Arguments.Contains("-NoExit", StringComparison.Ordinal));
    }

    [Fact]
    public void CreateStartInfo_WindowsFactoryForPowerShellScript_WrapsScriptInWindowsPowerShell()
    {
        var tool = new ExternalToolDefinition
        {
            Name = "PowerShell",
            Application = @"C:\tools\probe.ps1",
            RunInBackground = true
        };

        ProcessStartInfo startInfo = new WindowsExternalToolProcessStartInfoFactory()
            .CreateStartInfo(tool, tool.Application, "-Mode Validate", string.Empty);

        Assert.Equal("powershell.exe", startInfo.FileName);
        Assert.Contains("-ExecutionPolicy Bypass", startInfo.Arguments);
        Assert.Contains("-File", startInfo.Arguments);
        Assert.Contains("probe.ps1", startInfo.Arguments);
        Assert.Contains("-Mode Validate", startInfo.Arguments);
        Assert.False(startInfo.Arguments.Contains("-NoExit", StringComparison.Ordinal));
    }

    [Fact]
    public void CreateStartInfo_WindowsFactoryForVisibleToolThatShouldStayOpen_UsesTerminalShell()
    {
        var tool = new ExternalToolDefinition
        {
            Name = "Visible Keep Open",
            Application = "dotnet",
            RunInBackground = false,
            CloseOnCompletion = false
        };

        ProcessStartInfo startInfo = new WindowsExternalToolProcessStartInfoFactory()
            .CreateStartInfo(tool, "dotnet", "--info", string.Empty);

        Assert.Equal("cmd.exe", startInfo.FileName);
        Assert.StartsWith("/k ", startInfo.Arguments);
    }
}
