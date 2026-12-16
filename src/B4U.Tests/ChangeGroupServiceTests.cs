using System.Collections.Generic;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Services;
using B4U.Services.Base;
using Serilog;
using Xunit;

namespace B4U.Tests;

/// <summary>
/// Tests for ChangeGroupService validation logic.
/// These tests focus on input validation which doesn't require actual Perforce operations.
/// </summary>
public class ChangeGroupServiceTests
{
    /// <summary>
    /// Creates a ChangeGroupService configured for validation-only testing.
    /// </summary>
    private static ChangeGroupService CreateService()
    {
        // Use minimal dependencies - validation should short-circuit before P4 calls
        return new ChangeGroupService(
            new LoggerConfiguration().CreateLogger(),
            null!, // PerforceService - validation tests don't need it
            null!, // UserSettings - validation tests don't need it
            () => null); // PendingViewModel accessor
    }

    #region RemoveChangesFromGroupsAsync Validation Tests

    [Fact]
    public async Task RemoveChangesFromGroupsAsync_WithEmptyList_ReturnsFailure()
    {
        var service = CreateService();
        var result = await service.RemoveChangesFromGroupsAsync(new List<string>());

        Assert.False(result.Success);
        Assert.Equal("No changes provided.", result.Message);
    }

    [Fact]
    public async Task RemoveChangesFromGroupsAsync_WithNullList_ReturnsFailure()
    {
        var service = CreateService();
        var result = await service.RemoveChangesFromGroupsAsync(null!);

        Assert.False(result.Success);
        Assert.Equal("No changes provided.", result.Message);
    }

    #endregion

    #region AssignChangesToGroupAsync Validation Tests

    [Fact]
    public async Task AssignChangesToGroupAsync_WithEmptyGroupId_ReturnsFailure()
    {
        var service = CreateService();
        var changeIds = new List<string> { "12345" };

        var result = await service.AssignChangesToGroupAsync("", changeIds);

        Assert.False(result.Success);
        Assert.Equal("Invalid group or changes.", result.Message);
    }

    [Fact]
    public async Task AssignChangesToGroupAsync_WithWhitespaceGroupId_ReturnsFailure()
    {
        var service = CreateService();
        var changeIds = new List<string> { "12345" };

        var result = await service.AssignChangesToGroupAsync("   ", changeIds);

        Assert.False(result.Success);
        Assert.Equal("Invalid group or changes.", result.Message);
    }

    [Fact]
    public async Task AssignChangesToGroupAsync_WithNullGroupId_ReturnsFailure()
    {
        var service = CreateService();
        var changeIds = new List<string> { "12345" };

        var result = await service.AssignChangesToGroupAsync(null!, changeIds);

        Assert.False(result.Success);
        Assert.Equal("Invalid group or changes.", result.Message);
    }

    [Fact]
    public async Task AssignChangesToGroupAsync_WithEmptyChangeIds_ReturnsFailure()
    {
        var service = CreateService();

        var result = await service.AssignChangesToGroupAsync("group-1", new List<string>());

        Assert.False(result.Success);
        Assert.Equal("Invalid group or changes.", result.Message);
    }

    [Fact]
    public async Task AssignChangesToGroupAsync_WithNullChangeIds_ReturnsFailure()
    {
        var service = CreateService();

        var result = await service.AssignChangesToGroupAsync("group-1", null!);

        Assert.False(result.Success);
        Assert.Equal("Invalid group or changes.", result.Message);
    }

    #endregion
}
