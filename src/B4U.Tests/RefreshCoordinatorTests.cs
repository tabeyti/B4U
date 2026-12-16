using System;
using System.Threading.Tasks;
using B4U.Models;
using B4U.Services;
using Serilog;
using Xunit;

namespace B4U.Tests;

/// <summary>
/// Tests for RefreshCoordinator.
/// These tests focus on the ApplyRefreshPlanAsync null handling.
/// </summary>
public class RefreshCoordinatorTests
{
    /// <summary>
    /// Creates a RefreshCoordinator configured for testing.
    /// Note: Most methods require actual ViewModels, so we can only test null plan handling.
    /// </summary>
    private static RefreshCoordinator CreateService()
    {
        return new RefreshCoordinator(
            new LoggerConfiguration().CreateLogger(),
            null!, // PerforceService
            () => throw new NotImplementedException(),
            () => throw new NotImplementedException(),
            () => throw new NotImplementedException(),
            () => throw new NotImplementedException(),
            () => throw new NotImplementedException(),
            () => throw new NotImplementedException(),
            () => throw new NotImplementedException());
    }

    #region ApplyRefreshPlanAsync Tests

    [Fact]
    public async Task ApplyRefreshPlanAsync_WithNullPlan_ReturnsImmediately()
    {
        var service = CreateService();

        await service.ApplyRefreshPlanAsync(null);
    }

    [Fact]
    public async Task ApplyRefreshPlanAsync_WithEmptyPlan_ReturnsWithoutRefresh()
    {
        var service = CreateService();
        var emptyPlan = new RefreshPlan();

        await service.ApplyRefreshPlanAsync(emptyPlan);
    }

    #endregion
}
