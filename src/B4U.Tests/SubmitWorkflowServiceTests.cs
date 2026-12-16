using B4U.Models;
using B4U.Services.Workflows;

namespace B4U.Tests;

public sealed class SubmitWorkflowServiceTests
{
    [Fact]
    public void CreateSubmitOverrideContext_UsesResolvedLocalPaths()
    {
        ExternalToolExecutionContext context = SubmitWorkflowService.CreateSubmitOverrideContext(
            "1234",
            ["//depot/main/source/file.cpp"],
            [@"C:\workspace\main\source\file.cpp"],
            "test-user",
            "perforce:1666",
            "test-workspace",
            @"C:\workspace\main");

        Assert.Equal(["//depot/main/source/file.cpp"], context.DepotFiles);
        Assert.Equal([@"C:\workspace\main\source\file.cpp"], context.LocalFiles);
        Assert.DoesNotContain("//test-workspace/main/source/file.cpp", context.LocalFiles);
    }

    [Fact]
    public void CreateSubmitOverrideContext_FiltersBlankAndDuplicateResolvedPaths()
    {
        ExternalToolExecutionContext context = SubmitWorkflowService.CreateSubmitOverrideContext(
            "1234",
            ["//depot/main/a.txt", "//DEPOT/main/a.txt"],
            [@"C:\workspace\main\a.txt", "", @"c:\WORKSPACE\main\a.txt"],
            null,
            null,
            null,
            null);

        Assert.Single(context.DepotFiles);
        Assert.Single(context.LocalFiles);
        Assert.Equal(@"C:\workspace\main\a.txt", context.LocalFiles[0]);
    }
}
