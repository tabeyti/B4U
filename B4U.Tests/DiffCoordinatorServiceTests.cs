using System.Threading.Tasks;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Tools;
using Serilog;
using Xunit;

namespace B4U.Tests;

/// <summary>
/// Tests for DiffCoordinatorService validation logic.
/// These tests focus on input validation which doesn't require actual Perforce operations.
/// </summary>
public class DiffCoordinatorServiceTests
{
    /// <summary>
    /// Creates a DiffCoordinatorService configured for validation-only testing.
    /// </summary>
    private static DiffCoordinatorService CreateService()
    {
        return new DiffCoordinatorService(
            new LoggerConfiguration().CreateLogger(),
            null!, // PerforceService - validation tests don't need it
            new StubNotificationService(),
            new StubExternalDiffService(),
            null!, // DockFactory - validation tests don't need it
            () => null); // PendingViewModel accessor returns null (no selection)
    }

    /// <summary>
    /// Minimal stub for INotificationService.
    /// </summary>
    private class StubNotificationService : INotificationService
    {
        public string Message { get => string.Empty; set { } }
        public ReactiveUI.Interaction<Avalonia.Controls.Notifications.Notification, bool> NotifyInteraction => 
            new ReactiveUI.Interaction<Avalonia.Controls.Notifications.Notification, bool>();

        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(System.Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
    }

    /// <summary>
    /// Minimal stub for IExternalDiffService.
    /// </summary>
    private sealed class StubExternalDiffService : IExternalDiffService
    {
        public bool IsConfigured => false;

        public Task<bool> LaunchDiffAsync(string leftFile, string rightFile, string? leftLabel = null, string? rightLabel = null) =>
            Task.FromResult(false);

        public Task<bool> LaunchWorkspaceDiffAsync(string depotSpec, string localFile) =>
            Task.FromResult(false);

        public Task<bool> LaunchDepotDiffAsync(string leftSpec, string rightSpec) =>
            Task.FromResult(false);
    }

    #region DiffOpenedFileAgainstShelvedAsync Validation Tests

    [Fact]
    public async Task DiffOpenedFileAgainstShelvedAsync_WithEmptyDepotFile_ReturnsEarly()
    {
        var service = CreateService();
        
        // Should not throw - just returns early after notification
        await service.DiffOpenedFileAgainstShelvedAsync("");
    }

    [Fact]
    public async Task DiffOpenedFileAgainstShelvedAsync_WithWhitespaceDepotFile_ReturnsEarly()
    {
        var service = CreateService();
        
        await service.DiffOpenedFileAgainstShelvedAsync("   ");
    }

    [Fact]
    public async Task DiffOpenedFileAgainstShelvedAsync_WithNoSelectedChange_ReturnsEarly()
    {
        var service = CreateService();
        
        // PendingViewModel accessor returns null, so no selected change
        await service.DiffOpenedFileAgainstShelvedAsync("//depot/file.txt");
    }

    #endregion

    #region DiffShelvedFileAgainstWorkspaceAsync Validation Tests

    [Fact]
    public async Task DiffShelvedFileAgainstWorkspaceAsync_WithEmptyDepotFile_ReturnsEarly()
    {
        var service = CreateService();
        
        await service.DiffShelvedFileAgainstWorkspaceAsync("");
    }

    #endregion

    #region DiffShelvedFileAgainstHaveRevisionAsync Validation Tests

    [Fact]
    public async Task DiffShelvedFileAgainstHaveRevisionAsync_WithEmptyDepotFile_ReturnsEarly()
    {
        var service = CreateService();
        
        await service.DiffShelvedFileAgainstHaveRevisionAsync("");
    }

    [Fact]
    public async Task DiffShelvedFileAgainstHaveRevisionAsync_WithNoSelectedChange_ReturnsEarly()
    {
        var service = CreateService();
        
        await service.DiffShelvedFileAgainstHaveRevisionAsync("//depot/file.txt");
    }

    [Fact]
    public async Task DiffShelvedFileAgainstHeadRevision_WithEmptyDepotFile_ReturnsEarly()
    {
        var service = CreateService();

        await service.DiffShelvedFileAgainstHeadRevisionAsync("");
    }

    [Fact]
    public async Task DiffShelvedFileAgainstHeadRevision_WithNoSelectedChange_ReturnsEarly()
    {
        var service = CreateService();

        await service.DiffShelvedFileAgainstHeadRevisionAsync("//depot/file.txt");
    }

    [Fact]
    public void BuildLatestRevisionSpec_AppendsHeadRevision()
    {
        string spec = DiffCoordinatorService.BuildLatestRevisionSpec("//depot/main/file.cs");

        Assert.Equal("//depot/main/file.cs#head", spec);
    }

    [Theory]
    [InlineData("//depot/main/file.cs#5", "//depot/main/file.cs")]
    [InlineData("//depot/main/file.cs@=12345", "//depot/main/file.cs")]
    [InlineData("//depot/main/file.cs#head", "//depot/main/file.cs")]
    [InlineData("//depot/main/file.cs", "//depot/main/file.cs")]
    public void ExtractDepotPath_RemovesRevisionOrChangeSuffix(string input, string expected)
    {
        string result = DiffCoordinatorService.ExtractDepotPath(input);

        Assert.Equal(expected, result);
    }

    #endregion
}
