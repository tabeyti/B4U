using B4U.Perforce;
using B4U.Perforce.Models;

namespace B4U.Tests;

public class SearchChangesArgsTests
{
    [Fact]
    public void FileSearch_IncludesSafetyFlagsLimitAndFilespec()
    {
        IReadOnlyList<string> args = PerforceServiceExtensions.BuildSearchFilesArgs(new FileSearchRequest
        {
            FileSpec = "//.../*Hero.uasset*",
            MaxResults = 250,
            IncludeDeleted = false,
            IgnoreCase = true
        });

        Assert.Equal(["-e", "-i", "-m", "250", "//.../*Hero.uasset*"], args);
    }

    [Fact]
    public void NonExactSearch_AlwaysIncludesMaxAndFilespec()
    {
        IReadOnlyList<string> args = PerforceServiceExtensions.BuildSearchChangesArgs(new ChangeSearchRequest
        {
            FileSpec = "//depot/main/...",
            MaxResults = 250,
            Status = "submitted",
            User = "alice",
            Client = "main_ws"
        });

        Assert.Equal(["-L", "-m", "250", "-s", "submitted", "-u", "alice", "-c", "main_ws", "-t", "//depot/main/..."], args);
    }

    [Fact]
    public void ChangedFileSearch_BatchesExactChangeFilespecsAndIgnoresCase()
    {
        IReadOnlyList<string> args = PerforceServiceExtensions.BuildSearchChangedFilesArgs(new ChangedFileSearchRequest
        {
            FileSpecs =
            [
                "//depot/...Build.cs...@=100",
                "//depot/...Build.cs...@=101"
            ]
        });

        Assert.Equal(
            ["-i", "//depot/...Build.cs...@=100", "//depot/...Build.cs...@=101"],
            args);
    }

    [Fact]
    public void ExactSearch_UsesExactChangeArguments()
    {
        IReadOnlyList<string> args = PerforceServiceExtensions.BuildSearchChangesArgs(new ChangeSearchRequest
        {
            ExactChangeIds = ["100", "101"],
            FileSpec = "//..."
        });

        Assert.Equal(["-L", "-m", "1", "-t", "//...@=100"], args);
    }

    [Fact]
    public void FullDescriptions_UseLongDescriptionFlag()
    {
        IReadOnlyList<string> args = PerforceServiceExtensions.BuildSearchChangesArgs(new ChangeSearchRequest
        {
            FileSpec = "//depot/main/...",
            FullDescriptions = true,
            PreviewDescriptions = true
        });

        Assert.Equal("-l", args[0]);
        Assert.DoesNotContain("-L", args);
    }
}
