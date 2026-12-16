using B4U.Configuration;
using B4U.Models;
using B4U.Services;
using Serilog;

namespace B4U.Tests;

/// <summary>
/// Tests for ExternalToolService submit override functionality.
/// </summary>
public sealed class ExternalToolServiceSubmitOverrideTests : IDisposable
{
    private readonly ExternalToolService _service;
    private readonly ExternalToolSettings _settings;
    private readonly string _settingsPath;

    public ExternalToolServiceSubmitOverrideTests()
    {
        var logger = new LoggerConfiguration().CreateLogger();
        _settingsPath = Path.GetTempFileName();
        _settings = new ExternalToolSettings(_settingsPath);
        _service = new ExternalToolService(logger, _settings);
    }

    public void Dispose()
    {
        _service.Dispose();
        if (File.Exists(_settingsPath))
        {
            File.Delete(_settingsPath);
        }
    }

    [Fact]
    public void HasSubmitOverride_ReturnsFalse_WhenNoOverrideConfigured()
    {
        Assert.False(_service.HasSubmitOverride);
    }

    [Fact]
    public void HasSubmitOverride_ReturnsFalse_WhenOverrideToolIdIsEmpty()
    {
        _settings.SubmitOverrideToolId = "";
        Assert.False(_service.HasSubmitOverride);
    }

    [Fact]
    public void HasSubmitOverride_ReturnsFalse_WhenOverrideToolDoesNotExist()
    {
        _settings.SubmitOverrideToolId = "nonexistent-tool-id";
        Assert.False(_service.HasSubmitOverride);
    }

    [Fact]
    public void HasSubmitOverride_ReturnsFalse_WhenOverrideToolIsDisabled()
    {
        var tool = new ExternalToolDefinition
        {
            Id = "test-tool",
            Name = "Test Tool",
            Application = "test.exe",
            IsEnabled = false
        };
        _settings.Tools.Add(tool);
        _settings.SubmitOverrideToolId = "test-tool";

        Assert.False(_service.HasSubmitOverride);
    }

    [Fact]
    public void HasSubmitOverride_ReturnsTrue_WhenOverrideToolExistsAndEnabled()
    {
        var tool = new ExternalToolDefinition
        {
            Id = "test-tool",
            Name = "Test Tool",
            Application = "test.exe",
            IsEnabled = true
        };
        _settings.Tools.Add(tool);
        _settings.SubmitOverrideToolId = "test-tool";

        Assert.True(_service.HasSubmitOverride);
    }

    [Fact]
    public void GetSubmitOverrideTool_ReturnsNull_WhenNoOverrideConfigured()
    {
        Assert.Null(_service.GetSubmitOverrideTool());
    }

    [Fact]
    public void GetSubmitOverrideTool_ReturnsNull_WhenOverrideToolDoesNotExist()
    {
        _settings.SubmitOverrideToolId = "nonexistent-tool-id";
        Assert.Null(_service.GetSubmitOverrideTool());
    }

    [Fact]
    public void GetSubmitOverrideTool_ReturnsNull_WhenOverrideToolIsDisabled()
    {
        var tool = new ExternalToolDefinition
        {
            Id = "test-tool",
            Name = "Test Tool",
            Application = "test.exe",
            IsEnabled = false
        };
        _settings.Tools.Add(tool);
        _settings.SubmitOverrideToolId = "test-tool";

        Assert.Null(_service.GetSubmitOverrideTool());
    }

    [Fact]
    public void GetSubmitOverrideTool_ReturnsTool_WhenOverrideToolExistsAndEnabled()
    {
        var tool = new ExternalToolDefinition
        {
            Id = "test-tool",
            Name = "Test Tool",
            Application = "test.exe",
            IsEnabled = true
        };
        _settings.Tools.Add(tool);
        _settings.SubmitOverrideToolId = "test-tool";

        var result = _service.GetSubmitOverrideTool();

        Assert.NotNull(result);
        Assert.Equal("test-tool", result.Id);
        Assert.Equal("Test Tool", result.Name);
    }

    [Fact]
    public void SetSubmitOverrideTool_SetsOverrideToolId()
    {
        var tool = new ExternalToolDefinition
        {
            Id = "test-tool",
            Name = "Test Tool",
            Application = "test.exe",
            IsEnabled = true
        };
        _settings.Tools.Add(tool);

        _service.SetSubmitOverrideTool("test-tool");

        Assert.Equal("test-tool", _settings.SubmitOverrideToolId);
    }

    [Fact]
    public void SetSubmitOverrideTool_ClearsOverride_WhenPassedNull()
    {
        _settings.SubmitOverrideToolId = "existing-tool";

        _service.SetSubmitOverrideTool(null);

        Assert.Null(_settings.SubmitOverrideToolId);
    }

    [Fact]
    public void SubmitOverrideBehavior_DefaultsToReplaceNativeOperation()
    {
        Assert.Equal(ExternalToolOverrideBehavior.ReplaceNativeOperation, _service.SubmitOverrideBehavior);
    }

    [Fact]
    public void SetSubmitOverrideBehavior_SetsBehavior()
    {
        _service.SetSubmitOverrideBehavior(ExternalToolOverrideBehavior.RunThenContinueOnSuccess);

        Assert.Equal(ExternalToolOverrideBehavior.RunThenContinueOnSuccess, _settings.SubmitOverrideBehavior);
        Assert.Equal(ExternalToolOverrideBehavior.RunThenContinueOnSuccess, _service.SubmitOverrideBehavior);
    }

    [Fact]
    public void Reload_PreservesSubmitOverrideConfiguration()
    {
        var tool = new ExternalToolDefinition
        {
            Id = "test-tool",
            Name = "Test Tool",
            Application = "test.exe",
            IsEnabled = true
        };
        _settings.Tools.Add(tool);
        _settings.SubmitOverrideToolId = tool.Id;
        _settings.SubmitOverrideBehavior = ExternalToolOverrideBehavior.RunThenContinueOnSuccess;
        _settings.Save();

        _settings.Tools.Clear();
        _settings.SubmitOverrideToolId = null;
        _settings.SubmitOverrideBehavior = ExternalToolOverrideBehavior.ReplaceNativeOperation;

        _settings.Reload();

        Assert.Equal("test-tool", _settings.SubmitOverrideToolId);
        Assert.Equal(ExternalToolOverrideBehavior.RunThenContinueOnSuccess, _settings.SubmitOverrideBehavior);
    }

    [Fact]
    public async Task ExecuteSubmitOverrideAsync_ReturnsFailure_WhenNoOverrideConfigured()
    {
        var context = new ExternalToolExecutionContext
        {
            ChangelistNumber = "12345"
        };

        var result = await _service.ExecuteSubmitOverrideAsync("12345", context);

        Assert.False(result.Success);
        Assert.Contains("No submit override tool", result.ErrorMessage);
    }

    [Fact]
    public void ToolsChanged_FiresWhenSetSubmitOverrideTool_IsCalled()
    {
        bool eventFired = false;
        using var subscription = _service.ToolsChanged.Subscribe(_ => eventFired = true);

        _service.SetSubmitOverrideTool("some-tool-id");

        Assert.True(eventFired);
    }
}
