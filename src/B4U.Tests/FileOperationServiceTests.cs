using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Controls.Notifications;
using B4U.Models;
using B4U.Services;
using B4U.Services.Base;
using B4U.ViewModels.Tools.Pending;
using ReactiveUI;
using Serilog;
using Serilog.Events;
using Xunit;

namespace B4U.Tests;

/// <summary>
/// Tests for FileOperationService validation logic.
/// These tests focus on input validation which doesn't require actual Perforce operations.
/// </summary>
public class FileOperationServiceTests
{
    /// <summary>
    /// Creates a FileOperationService configured for validation-only testing.
    /// The service is set up with null dependencies since validation should short-circuit
    /// before any actual P4 operations are attempted.
    /// </summary>
    private static FileOperationService CreateServiceWithNullSelection()
    {
        // Use a null logger and notification service - validation tests don't need them
        // PerforceService is null - validation should short-circuit before P4 calls
        // PendingViewModel accessor returns null to simulate no selection
        return new FileOperationService(
            new LoggerConfiguration().CreateLogger(),
            null!,
            new StubNotificationService(),
            () => null!);
    }

    /// <summary>
    /// Minimal stub for INotificationService - does nothing but satisfies the interface.
    /// </summary>
    private class StubNotificationService : INotificationService
    {
        public string Message { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public Interaction<Notification, bool> NotifyInteraction => new Interaction<Notification, bool>();

        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
    }

    #region ShelveFilesAsync Validation Tests

    [Fact]
    public async Task ShelveFilesAsync_WithEmptyFiles_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.ShelveFilesAsync(new List<string>(), "12345");

        Assert.False(result.Success);
        Assert.Equal("No files provided", result.Message);
    }

    [Fact]
    public async Task ShelveFilesAsync_WithNullFiles_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.ShelveFilesAsync(null!, "12345");

        Assert.False(result.Success);
        Assert.Equal("No files provided", result.Message);
    }

    [Fact]
    public async Task ShelveFilesAsync_WithNoChangeId_AndNoSelectedChange_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var files = new List<string> { "//depot/file.txt" };

        var result = await service.ShelveFilesAsync(files);

        Assert.False(result.Success);
        Assert.Contains("Select a pending changelist", result.Message);
    }

    #endregion

    #region UnshelveFilesAsync Validation Tests

    [Fact]
    public async Task UnshelveFilesAsync_WithEmptyFiles_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.UnshelveFilesAsync(new List<string>(), "12345", "12345");

        Assert.False(result.Success);
        Assert.Equal("No files provided", result.Message);
    }

    [Fact]
    public async Task UnshelveFilesAsync_WithNoSourceOrTarget_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var files = new List<string> { "//depot/file.txt" };

        var result = await service.UnshelveFilesAsync(files);

        Assert.False(result.Success);
        Assert.Contains("Select a pending changelist", result.Message);
    }

    #endregion

    #region RevertFilesAsync Validation Tests

    [Fact]
    public async Task RevertFilesAsync_WithEmptyFiles_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.RevertFilesAsync(new List<string>());

        Assert.False(result.Success);
        Assert.Equal("No files provided", result.Message);
    }

    [Fact]
    public async Task RevertFilesAsync_WithNullFiles_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.RevertFilesAsync(null!);

        Assert.False(result.Success);
        Assert.Equal("No files provided", result.Message);
    }

    #endregion

    #region CheckoutFilesAsync Validation Tests

    [Fact]
    public async Task CheckoutFilesAsync_WithEmptyFiles_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.CheckoutFilesAsync(new List<string>());

        Assert.False(result.Success);
        Assert.Equal("No files provided", result.Message);
    }

    [Fact]
    public async Task CheckoutFilesAsync_WithNullFiles_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.CheckoutFilesAsync(null!);

        Assert.False(result.Success);
        Assert.Equal("No files provided", result.Message);
    }

    #endregion

    #region MarkForAddAsync Validation Tests

    [Fact]
    public async Task MarkForAddAsync_WithEmptyFiles_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.MarkForAddAsync(new List<string>());

        Assert.False(result.Success);
        Assert.Equal("No files provided", result.Message);
    }

    [Fact]
    public async Task MarkForAddAsync_WithNullFiles_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.MarkForAddAsync(null!);

        Assert.False(result.Success);
        Assert.Equal("No files provided", result.Message);
    }

    #endregion

    #region MarkForDeleteAsync Validation Tests

    [Fact]
    public async Task MarkForDeleteAsync_WithEmptyFiles_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.MarkForDeleteAsync(new List<string>());

        Assert.False(result.Success);
        Assert.Equal("No files provided", result.Message);
    }

    [Fact]
    public async Task MarkForDeleteAsync_WithNullFiles_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.MarkForDeleteAsync(null!);

        Assert.False(result.Success);
        Assert.Equal("No files provided", result.Message);
    }

    #endregion

    #region DeleteShelvedFilesAsync Validation Tests

    [Fact]
    public async Task DeleteShelvedFilesAsync_WithEmptyFiles_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.DeleteShelvedFilesAsync(new List<string>(), "12345");

        Assert.False(result.Success);
        Assert.Equal("No files provided", result.Message);
    }

    [Fact]
    public async Task DeleteShelvedFilesAsync_WithNoChangeId_AndNoSelectedChange_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var files = new List<string> { "//depot/file.txt" };

        var result = await service.DeleteShelvedFilesAsync(files);

        Assert.False(result.Success);
        Assert.Contains("Select a pending changelist", result.Message);
    }

    #endregion

    #region ReopenFilesToChangeAsync Validation Tests

    [Fact]
    public async Task ReopenFilesToChangeAsync_WithEmptyFiles_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.ReopenFilesToChangeAsync(new List<string>(), "12345");

        Assert.False(result.Success);
        Assert.Equal("No files provided", result.Message);
    }

    [Fact]
    public async Task ReopenFilesToChangeAsync_WithEmptyTargetChangeId_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var files = new List<string> { "//depot/file.txt" };

        var result = await service.ReopenFilesToChangeAsync(files, "");

        Assert.False(result.Success);
        Assert.Equal("Invalid changelist.", result.Message);
    }

    [Fact]
    public async Task ReopenFilesToChangeAsync_WithWhitespaceTargetChangeId_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var files = new List<string> { "//depot/file.txt" };

        var result = await service.ReopenFilesToChangeAsync(files, "   ");

        Assert.False(result.Success);
        Assert.Equal("Invalid changelist.", result.Message);
    }

    #endregion

    #region DeleteAllShelvedFilesInChangeAsync Validation Tests

    [Fact]
    public async Task DeleteAllShelvedFilesInChangeAsync_WithEmptyChangeId_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.DeleteAllShelvedFilesInChangeAsync("");

        Assert.False(result.Success);
        Assert.Equal("No changelist provided.", result.Message);
    }

    [Fact]
    public async Task DeleteAllShelvedFilesInChangeAsync_WithWhitespaceChangeId_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.DeleteAllShelvedFilesInChangeAsync("   ");

        Assert.False(result.Success);
        Assert.Equal("No changelist provided.", result.Message);
    }

    #endregion

    #region DeleteChangelistsAsync Validation Tests

    [Fact]
    public async Task DeleteChangelistsAsync_WithEmptyList_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.DeleteChangelistsAsync(new List<string>());

        Assert.False(result.Success);
        Assert.Equal("No changelists provided.", result.Message);
    }

    [Fact]
    public async Task DeleteChangelistsAsync_WithNullList_ReturnsFailure()
    {
        var service = CreateServiceWithNullSelection();
        var result = await service.DeleteChangelistsAsync(null!);

        Assert.False(result.Success);
        Assert.Equal("No changelists provided.", result.Message);
    }

    #endregion

    #region GetSelectedPendingChangeId Tests

    [Fact]
    public void GetSelectedPendingChangeId_WithNoSelection_ReturnsNull()
    {
        var service = CreateServiceWithNullSelection();
        var result = service.GetSelectedPendingChangeId();

        Assert.Null(result);
    }

    #endregion
}
