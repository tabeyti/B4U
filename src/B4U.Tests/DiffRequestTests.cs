using B4U.Models;

namespace B4U.Tests;

/// <summary>
/// Tests for DiffRequest factory methods and model correctness.
/// </summary>
public sealed class DiffRequestTests
{
    [Fact]
    public void ForSubmittedChange_CreatesCorrectRequest()
    {
        var request = DiffRequest.ForSubmittedChange("//depot/main/foo.cs", "12345");

        Assert.Equal(DiffRequestType.SubmittedChange, request.Type);
        Assert.Equal("//depot/main/foo.cs", request.DepotFile);
        Assert.Equal("12345", request.ChangeNumber);
        Assert.Null(request.LeftSpec);
        Assert.Null(request.RightSpec);
        Assert.Equal("foo.cs @prev vs @12345", request.Description);
    }

    [Fact]
    public void ForPendingFile_CreatesCorrectRequest()
    {
        var request = DiffRequest.ForPendingFile("//depot/main/bar.cs");

        Assert.Equal(DiffRequestType.PendingFile, request.Type);
        Assert.Equal("//depot/main/bar.cs", request.DepotFile);
        Assert.Null(request.ChangeNumber);
        Assert.Null(request.LeftSpec);
        Assert.Null(request.RightSpec);
        Assert.Equal("bar.cs #have vs workspace", request.Description);
    }

    [Fact]
    public void ForExplicitDiff_CreatesCorrectRequest()
    {
        var request = DiffRequest.ForExplicitDiff(
            "//depot/main/foo.cs#1",
            "//depot/main/foo.cs#2");

        Assert.Equal(DiffRequestType.Explicit, request.Type);
        Assert.Equal("//depot/main/foo.cs#2", request.DepotFile);
        Assert.Equal("//depot/main/foo.cs#1", request.LeftSpec);
        Assert.Equal("//depot/main/foo.cs#2", request.RightSpec);
        Assert.Null(request.ChangeNumber);
        Assert.Equal("foo.cs#1 vs foo.cs#2", request.Description);
    }

    [Fact]
    public void ForExplicitDiff_WithShelvedSpec_CreatesCorrectRequest()
    {
        var request = DiffRequest.ForExplicitDiff(
            "//depot/main/foo.cs#3",
            "//depot/main/foo.cs@=99999");

        Assert.Equal(DiffRequestType.Explicit, request.Type);
        Assert.Equal("//depot/main/foo.cs#3", request.LeftSpec);
        Assert.Equal("//depot/main/foo.cs@=99999", request.RightSpec);
    }

    [Theory]
    [InlineData("//depot/main/foo.cs#head")]
    [InlineData("//depot/main/foo.cs@=99999")]
    public void ForWorkspaceSpec_CreatesCorrectRequest(string workspaceSpec)
    {
        var request = DiffRequest.ForWorkspaceSpec(workspaceSpec);

        Assert.Equal(DiffRequestType.WorkspaceAgainstSpec, request.Type);
        Assert.Equal(workspaceSpec, request.DepotFile);
        Assert.Equal(workspaceSpec, request.WorkspaceSpec);
        Assert.Null(request.LeftSpec);
        Assert.Null(request.RightSpec);
        Assert.Contains(" vs workspace", request.Description);
    }

    [Theory]
    [InlineData("//depot/main/file.cs")]
    [InlineData("//depot/branch/sub/deep/file.txt")]
    [InlineData("//depot/file")]
    public void ForPendingFile_AcceptsVariousDepotPaths(string depotPath)
    {
        var request = DiffRequest.ForPendingFile(depotPath);

        Assert.Equal(depotPath, request.DepotFile);
        Assert.Equal(DiffRequestType.PendingFile, request.Type);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("12345")]
    [InlineData("999999")]
    public void ForSubmittedChange_AcceptsVariousChangeNumbers(string changeNumber)
    {
        var request = DiffRequest.ForSubmittedChange("//depot/file.cs", changeNumber);

        Assert.Equal(changeNumber, request.ChangeNumber);
    }

    [Fact]
    public void ForPendingFile_WithRevisionSpecifier_PreservesSpecifier()
    {
        // Shelved files include revision specifier like "//depot/file.cs#5"
        var request = DiffRequest.ForPendingFile("//depot/main/foo.cs#5");

        Assert.Equal(DiffRequestType.PendingFile, request.Type);
        Assert.Equal("//depot/main/foo.cs#5", request.DepotFile);
    }

    [Theory]
    [InlineData("//depot/file.cs#1")]
    [InlineData("//depot/file.cs#99")]
    [InlineData("//depot/deep/path/file.txt#123")]
    public void ForPendingFile_WithVariousRevisions_PreservesFullSpec(string depotSpec)
    {
        var request = DiffRequest.ForPendingFile(depotSpec);

        Assert.Equal(depotSpec, request.DepotFile);
        Assert.Equal(DiffRequestType.PendingFile, request.Type);
    }
}
