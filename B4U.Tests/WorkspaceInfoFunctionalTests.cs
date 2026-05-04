using B4U.Perforce;
using B4U.Perforce.Records;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class WorkspaceInfoFunctionalTests
{
    private const string EnvironmentPrefix = "B4U_WORKSPACE_INFO_TEST";

    [Fact]
    public async Task CoreWorkspaceInfoApis_ReturnExpectedLiveConnectionData()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();

        InfoRecord? info = await service.GetInfo();
        Assert.NotNull(info);
        Assert.Equal(environment.AdminUser, info!.UserName);
        Assert.Equal(environment.AdminClient, info.ClientName);
        Assert.False(string.IsNullOrWhiteSpace(info.ServerAddress));
        Assert.False(string.IsNullOrWhiteSpace(info.ServerVersion));
        Assert.False(string.IsNullOrWhiteSpace(info.ClientRoot));
        Assert.True(Directory.Exists(info.ClientRoot));

        IReadOnlyList<UserRecord> users = await service.UsersAsync(TestContext.Current.CancellationToken);
        Assert.Contains(users, user => string.Equals(user.User, environment.AdminUser, StringComparison.OrdinalIgnoreCase));

        IReadOnlyList<WorkspaceRecord> workspaces = await service.WorkspacesAsync(
            user: environment.AdminUser,
            workspaceNameFilter: environment.AdminClient,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.Contains(workspaces, workspace => string.Equals(workspace.Client, environment.AdminClient, StringComparison.OrdinalIgnoreCase));

        WorkspaceSpecRecord? workspaceSpec = await service.GetWorkspaceSpecAsync(
            environment.AdminClient,
            TestContext.Current.CancellationToken);
        Assert.NotNull(workspaceSpec);
        Assert.Equal(environment.AdminClient, workspaceSpec!.Client);
        Assert.False(string.IsNullOrWhiteSpace(workspaceSpec.Root));

        IReadOnlyList<DepotRecord> depots = await service.DepotsAsync(TestContext.Current.CancellationToken);
        Assert.NotEmpty(depots);
        Assert.All(depots, depot => Assert.False(string.IsNullOrWhiteSpace(depot.Name)));
    }

    [Fact]
    public async Task WhereAsync_MapsTrackedWorkspaceFileFromLocalAndDepotPaths()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string localPath, string depotPath)? trackedFile =
            await FunctionalTestEnvironment.TryFindTrackedWorkspaceFileAsync(service, TestContext.Current.CancellationToken);
        if (trackedFile is null)
        {
            Console.WriteLine("SKIP: No synced tracked file was found under the current client root.");
            return;
        }

        WhereRecord? fromLocal = await service.WhereAsync(trackedFile.Value.localPath, TestContext.Current.CancellationToken);
        Assert.NotNull(fromLocal);
        Assert.Equal(trackedFile.Value.depotPath, fromLocal!.DepotFile);
        Assert.False(string.IsNullOrWhiteSpace(fromLocal.ClientFile));
        Assert.False(string.IsNullOrWhiteSpace(fromLocal.Path));

        WhereRecord? fromDepot = await service.WhereAsync(trackedFile.Value.depotPath, TestContext.Current.CancellationToken);
        Assert.NotNull(fromDepot);
        Assert.Equal(trackedFile.Value.depotPath, fromDepot!.DepotFile);
        Assert.False(string.IsNullOrWhiteSpace(fromDepot.ClientFile));
        Assert.False(string.IsNullOrWhiteSpace(fromDepot.Path));
    }
}
