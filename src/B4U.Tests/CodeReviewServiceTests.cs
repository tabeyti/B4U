using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using B4U.Models.CodeReview;
using B4U.Models.Swarm;
using B4U.Services;
using B4U.Services.Base;
using B4U.Tests.Stubs;

namespace B4U.Tests;

/// <summary>
/// Tests for CodeReviewService DTO-to-domain mapping, comment threading,
/// transition enablement, version-pair building, and file path computation.
/// </summary>
public sealed class CodeReviewServiceTests
{
    // ──────────────────────────────────────────────────────────────
    // Comment → Thread grouping
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void GroupCommentsIntoThreads_EmptyList_ReturnsEmpty()
    {
        List<CodeReviewThread> result = CodeReviewService.GroupCommentsIntoThreads([], null);

        Assert.Empty(result);
    }

    [Fact]
    public void GroupCommentsIntoThreads_SingleReviewLevelComment_CreatesOneThread()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Looks good", context: new SwarmApiCommentContext { Review = 100 })
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, "bob");

        Assert.Single(threads);
        Assert.True(threads[0].IsReviewLevel);
        Assert.Equal("Looks good", threads[0].RootComment.Body);
        Assert.Empty(threads[0].Replies);
    }

    [Fact]
    public void GroupCommentsIntoThreads_CommentWithReply_GroupsCorrectly()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Please fix this", context: new SwarmApiCommentContext
            {
                File = "//depot/main/foo.cs",
                RightLine = 42,
                VersionRaw = JsonDocument.Parse("1").RootElement.Clone()
            }),
            MakeComment(2, "bob", "Fixed!", context: new SwarmApiCommentContext
            {
                Comment = 1
            }, time: 200)
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, "bob");

        Assert.Single(threads);
        Assert.Equal("//depot/main/foo.cs", threads[0].FilePath);
        Assert.Equal(42, threads[0].RightLine);
        Assert.Equal("Please fix this", threads[0].RootComment.Body);
        Assert.Single(threads[0].Replies);
        Assert.Equal("Fixed!", threads[0].Replies[0].Body);
        Assert.True(threads[0].Replies[0].IsOwnComment);
        Assert.False(threads[0].RootComment.IsOwnComment);
    }

    [Fact]
    public void GroupCommentsIntoThreads_MultipleReplies_SortedByTime()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Root comment", time: 100),
            MakeComment(3, "charlie", "Third reply", context: new SwarmApiCommentContext { Comment = 1 }, time: 300),
            MakeComment(2, "bob", "Second reply", context: new SwarmApiCommentContext { Comment = 1 }, time: 200)
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, null);

        Assert.Single(threads);
        Assert.Equal(2, threads[0].Replies.Count);
        Assert.Equal("Second reply", threads[0].Replies[0].Body);
        Assert.Equal("Third reply", threads[0].Replies[1].Body);
    }

    [Fact]
    public void GroupCommentsIntoThreads_MixedFileAndReviewLevel_SortsByFileThenLine()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Review level", time: 100),
            MakeComment(2, "alice", "Line 10 comment", context: new SwarmApiCommentContext
            {
                File = "//depot/main/bar.cs", RightLine = 10
            }, time: 200),
            MakeComment(3, "alice", "Line 5 comment", context: new SwarmApiCommentContext
            {
                File = "//depot/main/bar.cs", RightLine = 5
            }, time: 300),
            MakeComment(4, "alice", "Other file", context: new SwarmApiCommentContext
            {
                File = "//depot/main/aaa.cs", RightLine = 1
            }, time: 400)
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, null);

        Assert.Equal(4, threads.Count);
        // File threads first, sorted by file name then line
        Assert.Equal("//depot/main/aaa.cs", threads[0].FilePath);
        Assert.Equal("//depot/main/bar.cs", threads[1].FilePath);
        Assert.Equal(5, threads[1].RightLine);
        Assert.Equal("//depot/main/bar.cs", threads[2].FilePath);
        Assert.Equal(10, threads[2].RightLine);
        // Review-level last
        Assert.True(threads[3].IsReviewLevel);
    }

    [Fact]
    public void GroupCommentsIntoThreads_DeepChain_ThreeLevels_AllUnderRoot()
    {
        // A → B → C: Swarm chains replies so C.context.comment = B, B.context.comment = A
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Root", context: new SwarmApiCommentContext
            {
                File = "//depot/main/foo.cs", RightLine = 10
            }, time: 100),
            MakeComment(2, "bob", "Reply to root", context: new SwarmApiCommentContext { Comment = 1 }, time: 200),
            MakeComment(3, "charlie", "Reply to reply", context: new SwarmApiCommentContext { Comment = 2 }, time: 300)
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, null);

        Assert.Single(threads);
        Assert.Equal("Root", threads[0].RootComment.Body);
        Assert.Equal(2, threads[0].Replies.Count);
        Assert.Equal("Reply to root", threads[0].Replies[0].Body);
        Assert.Equal("Reply to reply", threads[0].Replies[1].Body);
        Assert.Equal("//depot/main/foo.cs", threads[0].FilePath);
        Assert.Equal(10, threads[0].RightLine);
    }

    [Fact]
    public void GroupCommentsIntoThreads_DeepChain_FourLevels_AllUnderRoot()
    {
        // A → B → C → D: four levels deep
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Root", time: 100),
            MakeComment(2, "bob", "L2", context: new SwarmApiCommentContext { Comment = 1 }, time: 200),
            MakeComment(3, "charlie", "L3", context: new SwarmApiCommentContext { Comment = 2 }, time: 300),
            MakeComment(4, "dave", "L4", context: new SwarmApiCommentContext { Comment = 3 }, time: 400)
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, null);

        Assert.Single(threads);
        Assert.Equal("Root", threads[0].RootComment.Body);
        Assert.Equal(3, threads[0].Replies.Count);
        Assert.Equal("L2", threads[0].Replies[0].Body);
        Assert.Equal("L3", threads[0].Replies[1].Body);
        Assert.Equal("L4", threads[0].Replies[2].Body);
    }

    [Fact]
    public void GroupCommentsIntoThreads_DeepChain_RepliesSortedByTime()
    {
        // A → B → C but C has earlier timestamp than B (edge case)
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Root", time: 100),
            MakeComment(2, "bob", "Later reply", context: new SwarmApiCommentContext { Comment = 1 }, time: 300),
            MakeComment(3, "charlie", "Earlier deep reply", context: new SwarmApiCommentContext { Comment = 2 }, time: 200)
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, null);

        Assert.Single(threads);
        Assert.Equal(2, threads[0].Replies.Count);
        Assert.Equal("Earlier deep reply", threads[0].Replies[0].Body);
        Assert.Equal("Later reply", threads[0].Replies[1].Body);
    }

    [Fact]
    public void GroupCommentsIntoThreads_TaskState_DetectsUnresolvedTasks()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Please fix", taskState: "open", time: 100),
            MakeComment(2, "bob", "Done", context: new SwarmApiCommentContext { Comment = 1 }, time: 200)
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, null);

        Assert.Single(threads);
        Assert.True(threads[0].HasUnresolvedTask);
        Assert.Equal(CommentTaskState.Open, threads[0].RootComment.TaskState);
    }

    [Fact]
    public void GroupCommentsIntoThreads_AddressedTask_NotUnresolved()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Please fix", taskState: "addressed", time: 100)
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, null);

        Assert.Single(threads);
        Assert.False(threads[0].HasUnresolvedTask);
        Assert.Equal(CommentTaskState.Addressed, threads[0].RootComment.TaskState);
    }

    [Fact]
    public void GroupCommentsIntoThreads_DescriptionComment_MarkedCorrectly()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Description note", context: new SwarmApiCommentContext { Description = 100 })
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, null);

        Assert.Single(threads);
        Assert.True(threads[0].IsDescriptionComment);
        Assert.False(threads[0].IsReviewLevel);
    }

    [Fact]
    public void GroupCommentsIntoThreads_OwnComment_DetectedByUser()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "My comment")
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, "alice");

        Assert.True(threads[0].RootComment.IsOwnComment);
    }

    [Fact]
    public void GroupCommentsIntoThreads_OwnComment_CaseInsensitive()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "Alice", "My comment")
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, "alice");

        Assert.True(threads[0].RootComment.IsOwnComment);
    }

    // ──────────────────────────────────────────────────────────────
    // Transition mapping
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void MapTransitions_AllStates_MapsCorrectly()
    {
        var transitions = new List<SwarmApiTransition>
        {
            new() { State = "approved", Label = "Approve" },
            new() { State = "rejected", Label = "Reject" },
            new() { State = "needsRevision", Label = "Needs Revision" },
            new() { State = "archived", Label = "Archive" },
            new() { State = "committed", Label = "Commit" }
        };

        CodeReviewTransitions result = CodeReviewService.MapTransitions(transitions);

        Assert.True(result.CanApprove);
        Assert.True(result.CanReject);
        Assert.True(result.CanNeedsRevision);
        Assert.True(result.CanArchive);
        Assert.True(result.CanCommit);
    }

    [Fact]
    public void MapTransitions_Empty_AllFalse()
    {
        CodeReviewTransitions result = CodeReviewService.MapTransitions([]);

        Assert.False(result.CanApprove);
        Assert.False(result.CanReject);
        Assert.False(result.CanNeedsRevision);
        Assert.False(result.CanArchive);
        Assert.False(result.CanCommit);
    }

    [Fact]
    public void MapTransitions_PartialStates_OnlyMappedOnesTrue()
    {
        var transitions = new List<SwarmApiTransition>
        {
            new() { State = "approved", Label = "Approve" },
            new() { State = "needsRevision", Label = "Needs Revision" }
        };

        CodeReviewTransitions result = CodeReviewService.MapTransitions(transitions);

        Assert.True(result.CanApprove);
        Assert.False(result.CanReject);
        Assert.True(result.CanNeedsRevision);
        Assert.False(result.CanArchive);
        Assert.False(result.CanCommit);
    }

    // ──────────────────────────────────────────────────────────────
    // Relative path computation
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void ComputeRelativePaths_CommonPrefix_StripsCorrectly()
    {
        var files = new List<CodeReviewFileChange>
        {
            new() { DepotPath = "//depot/main/src/foo.cs" },
            new() { DepotPath = "//depot/main/src/bar.cs" },
            new() { DepotPath = "//depot/main/src/sub/baz.cs" }
        };

        CodeReviewService.ComputeRelativePaths(files);

        Assert.Equal("foo.cs", files[0].RelativePath);
        Assert.Equal("bar.cs", files[1].RelativePath);
        Assert.Equal("sub/baz.cs", files[2].RelativePath);
    }

    [Fact]
    public void ComputeRelativePaths_DifferentRoots_MinimalPrefix()
    {
        var files = new List<CodeReviewFileChange>
        {
            new() { DepotPath = "//depot/main/src/foo.cs" },
            new() { DepotPath = "//depot/main/tests/bar.cs" }
        };

        CodeReviewService.ComputeRelativePaths(files);

        Assert.Equal("src/foo.cs", files[0].RelativePath);
        Assert.Equal("tests/bar.cs", files[1].RelativePath);
    }

    [Fact]
    public void ComputeRelativePaths_SingleFile_UsesFilename()
    {
        var files = new List<CodeReviewFileChange>
        {
            new() { DepotPath = "//depot/main/src/deep/nested/foo.cs" }
        };

        CodeReviewService.ComputeRelativePaths(files);

        Assert.Equal("foo.cs", files[0].RelativePath);
    }

    [Fact]
    public void ComputeRelativePaths_EmptyList_NoException()
    {
        CodeReviewService.ComputeRelativePaths([]);
    }

    // ──────────────────────────────────────────────────────────────
    // Version pair building
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void BuildVersionPair_BaseToLatest_ReturnsCorrectPair()
    {
        var service = CreateService();
        var versions = new List<CodeReviewVersion>
        {
            new() { VersionNumber = 1, Change = 1001, Pending = true },
            new() { VersionNumber = 2, Change = 1002, Pending = true },
            new() { VersionNumber = 3, Change = 1003, Pending = false }
        };

        CodeReviewVersionPair? pair = service.BuildVersionPair(versions, fromVersion: 0, toVersion: 3);

        Assert.NotNull(pair);
        Assert.Equal(0, pair.FromVersion);
        Assert.Equal(3, pair.ToVersion);
        Assert.Null(pair.FromChange);
        Assert.Equal(1003, pair.ToChange);
        Assert.False(pair.FromPending);
        Assert.False(pair.ToPending);
        Assert.Equal("Base → v3", pair.DisplayLabel);
    }

    [Fact]
    public void BuildVersionPair_VersionToVersion_ReturnsCorrectPair()
    {
        var service = CreateService();
        var versions = new List<CodeReviewVersion>
        {
            new() { VersionNumber = 1, Change = 1001, Pending = true },
            new() { VersionNumber = 2, Change = 1002, Pending = true }
        };

        CodeReviewVersionPair? pair = service.BuildVersionPair(versions, fromVersion: 1, toVersion: 2);

        Assert.NotNull(pair);
        Assert.Equal(1, pair.FromVersion);
        Assert.Equal(2, pair.ToVersion);
        Assert.Equal(1001, pair.FromChange);
        Assert.Equal(1002, pair.ToChange);
        Assert.True(pair.FromPending);
        Assert.True(pair.ToPending);
        Assert.Equal("v1 → v2", pair.DisplayLabel);
    }

    [Fact]
    public void BuildVersionPair_InvalidToVersion_ReturnsNull()
    {
        var service = CreateService();
        var versions = new List<CodeReviewVersion>
        {
            new() { VersionNumber = 1, Change = 1001, Pending = true }
        };

        CodeReviewVersionPair? pair = service.BuildVersionPair(versions, fromVersion: 0, toVersion: 99);

        Assert.Null(pair);
    }

    [Fact]
    public void BuildVersionPair_EmptyVersions_ReturnsNull()
    {
        var service = CreateService();

        CodeReviewVersionPair? pair = service.BuildVersionPair([], fromVersion: 0, toVersion: 1);

        Assert.Null(pair);
    }

    [Fact]
    public void BuildVersionPair_ZeroToVersion_ReturnsNull()
    {
        var service = CreateService();
        var versions = new List<CodeReviewVersion>
        {
            new() { VersionNumber = 1, Change = 1001, Pending = true }
        };

        CodeReviewVersionPair? pair = service.BuildVersionPair(versions, fromVersion: 0, toVersion: 0);

        Assert.Null(pair);
    }

    // ──────────────────────────────────────────────────────────────
    // Task state parsing
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void GroupCommentsIntoThreads_VerifiedTask_MapsCorrectly()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Fix this", taskState: "verified")
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, null);

        Assert.Equal(CommentTaskState.Verified, threads[0].RootComment.TaskState);
        Assert.False(threads[0].HasUnresolvedTask);
    }

    [Fact]
    public void GroupCommentsIntoThreads_RegularComment_TaskStateIsComment()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Just a note", taskState: null)
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, null);

        Assert.Equal(CommentTaskState.Comment, threads[0].RootComment.TaskState);
    }

    // ──────────────────────────────────────────────────────────────
    // BuildTaskSummary
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void BuildTaskSummary_EmptyThreads_ReturnsEmpty()
    {
        TaskSummary result = CodeReviewService.BuildTaskSummary([]);

        Assert.False(result.HasTasks);
        Assert.Equal(0, result.Total);
        Assert.Equal(0, result.Open);
        Assert.Equal(0, result.Addressed);
        Assert.Equal(0, result.Verified);
        Assert.Equal("No tasks", result.ProgressLabel);
        Assert.Equal(0.0, result.Progress);
    }

    [Fact]
    public void BuildTaskSummary_OnlyRegularComments_ReturnsEmpty()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Just a note"),
            MakeComment(2, "bob", "Me too", context: new SwarmApiCommentContext { Comment = 1 }, time: 200)
        };
        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, null);

        TaskSummary result = CodeReviewService.BuildTaskSummary(threads);

        Assert.False(result.HasTasks);
        Assert.Equal(0, result.Total);
    }

    [Fact]
    public void BuildTaskSummary_MixedStates_CountsCorrectly()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Fix this", taskState: "open"),
            MakeComment(2, "bob", "And this", taskState: "addressed"),
            MakeComment(3, "charlie", "Done here", taskState: "verified"),
            MakeComment(4, "dave", "Just a comment")
        };
        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, null);

        TaskSummary result = CodeReviewService.BuildTaskSummary(threads);

        Assert.True(result.HasTasks);
        Assert.Equal(3, result.Total);
        Assert.Equal(1, result.Open);
        Assert.Equal(1, result.Addressed);
        Assert.Equal(1, result.Verified);
        Assert.Equal(2, result.Resolved);
        Assert.False(result.AllResolved);
        Assert.Equal("2/3 resolved", result.ProgressLabel);
        Assert.True(result.Progress > 0.66 && result.Progress < 0.67);
    }

    [Fact]
    public void BuildTaskSummary_AllResolved_ProgressIsOne()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Done", taskState: "verified"),
            MakeComment(2, "bob", "Also done", taskState: "addressed")
        };
        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, null);

        TaskSummary result = CodeReviewService.BuildTaskSummary(threads);

        Assert.True(result.AllResolved);
        Assert.Equal(1.0, result.Progress);
        Assert.Equal("2/2 resolved", result.ProgressLabel);
    }

    [Fact]
    public void BuildTaskSummary_TasksInReplies_AreCounted()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Root comment"),
            MakeComment(2, "bob", "Task in reply", context: new SwarmApiCommentContext { Comment = 1 }, taskState: "open", time: 200)
        };
        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, null);

        TaskSummary result = CodeReviewService.BuildTaskSummary(threads);

        Assert.True(result.HasTasks);
        Assert.Equal(1, result.Total);
        Assert.Equal(1, result.Open);
    }

    // ──────────────────────────────────────────────────────────────
    // TaskSummary model properties
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void TaskSummary_Empty_HasCorrectDefaults()
    {
        TaskSummary empty = TaskSummary.Empty;

        Assert.Equal(0, empty.Total);
        Assert.Equal(0, empty.Open);
        Assert.Equal(0, empty.Addressed);
        Assert.Equal(0, empty.Verified);
        Assert.Equal(0, empty.Resolved);
        Assert.False(empty.HasTasks);
        Assert.False(empty.AllResolved);
        Assert.Equal(0.0, empty.Progress);
        Assert.Equal("No tasks", empty.ProgressLabel);
    }

    [Fact]
    public void TaskSummary_ResolvedIsAddressedPlusVerified()
    {
        var summary = new TaskSummary { Total = 5, Open = 1, Addressed = 2, Verified = 2 };

        Assert.Equal(4, summary.Resolved);
        Assert.False(summary.AllResolved);
    }

    // ──────────────────────────────────────────────────────────────
    // TaskItem model
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void TaskItem_FileAnchored_LocationLabel_IncludesLineNumber()
    {
        var thread = new CodeReviewThread
        {
            ThreadId = 1,
            RootComment = new CodeReviewComment
            {
                CommentId = 1, Author = "alice", Body = "Fix this",
                TaskState = CommentTaskState.Open,
                CreatedUtc = DateTime.UtcNow
            },
            Replies = [],
            FilePath = "//depot/main/src/foo.cs",
            RightLine = 42
        };
        var item = new TaskItem { Comment = thread.RootComment, Thread = thread };

        Assert.True(item.IsFileAnchored);
        Assert.Equal("foo.cs", item.FileLabel);
        Assert.Equal("foo.cs:42", item.LocationLabel);
        Assert.Equal("Open", item.StateLabel);
    }

    [Fact]
    public void TaskItem_ReviewLevel_LocationLabel_IsReview()
    {
        var thread = new CodeReviewThread
        {
            ThreadId = 2,
            RootComment = new CodeReviewComment
            {
                CommentId = 2, Author = "bob", Body = "Addressed it",
                TaskState = CommentTaskState.Addressed,
                CreatedUtc = DateTime.UtcNow
            },
            Replies = [],
            FilePath = null
        };
        var item = new TaskItem { Comment = thread.RootComment, Thread = thread };

        Assert.False(item.IsFileAnchored);
        Assert.Equal("Review", item.FileLabel);
        Assert.Equal("Review", item.LocationLabel);
        Assert.Equal("Addressed", item.StateLabel);
    }

    [Fact]
    public void TaskItem_VerifiedState_StateLabelIsVerified()
    {
        var thread = new CodeReviewThread
        {
            ThreadId = 3,
            RootComment = new CodeReviewComment
            {
                CommentId = 3, Author = "charlie", Body = "All good",
                TaskState = CommentTaskState.Verified,
                CreatedUtc = DateTime.UtcNow
            },
            Replies = []
        };
        var item = new TaskItem { Comment = thread.RootComment, Thread = thread };

        Assert.Equal("Verified", item.StateLabel);
    }

    // ──────────────────────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────────────────────

    private static SwarmApiComment MakeComment(
        int id,
        string user,
        string body,
        SwarmApiCommentContext? context = null,
        string? taskState = null,
        long time = 100)
    {
        return new SwarmApiComment
        {
            Id = id,
            User = user,
            Body = body,
            Time = time,
            Updated = time,
            TaskState = taskState,
            Context = context
        };
    }

    // ──────────────────────────────────────────────────────────────
    // Comment context deserialization (polymorphic fields)
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void CommentContext_VersionAsString_ParsesCorrectly()
    {
        const string json = """
            { "file": "//depot/foo.cs", "version": "1", "rightLine": 78 }
            """;
        var ctx = JsonSerializer.Deserialize<SwarmApiCommentContext>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(ctx);
        Assert.Equal(1, ctx!.Version);
        Assert.Equal("//depot/foo.cs", ctx.File);
        Assert.Equal(78, ctx.RightLine);
    }

    [Fact]
    public void CommentContext_VersionAsInt_ParsesCorrectly()
    {
        const string json = """
            { "version": 2 }
            """;
        var ctx = JsonSerializer.Deserialize<SwarmApiCommentContext>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(ctx);
        Assert.Equal(2, ctx!.Version);
    }

    [Fact]
    public void CommentContext_VersionNull_ReturnsNull()
    {
        const string json = """
            { "version": null }
            """;
        var ctx = JsonSerializer.Deserialize<SwarmApiCommentContext>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(ctx);
        Assert.Null(ctx!.Version);
    }

    [Fact]
    public void CommentContext_ContentAsArray_DeserializesWithoutError()
    {
        const string json = """
            {
                "file": "//depot/foo.cpp",
                "content": ["+\t{", "+\t\treturn false;", "+\t}"],
                "version": "1",
                "rightLine": 78,
                "line": 78,
                "type": "text",
                "review": 1118886,
                "md5": "abc123",
                "name": "foo.cpp"
            }
            """;
        var ctx = JsonSerializer.Deserialize<SwarmApiCommentContext>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(ctx);
        Assert.Equal("//depot/foo.cpp", ctx!.File);
        Assert.Equal(1, ctx.Version);
        Assert.Equal(78, ctx.RightLine);
        Assert.Equal(78, ctx.Line);
        Assert.Equal("text", ctx.Type);
        Assert.Equal(1118886, ctx.Review);
        Assert.Equal("abc123", ctx.Md5);
        Assert.Equal("foo.cpp", ctx.Name);
        // Content is a JsonElement array, not null
        Assert.NotNull(ctx.Content);
        Assert.Equal(JsonValueKind.Array, ctx.Content!.Value.ValueKind);
    }

    [Fact]
    public void CommentContext_ContentNull_DeserializesWithoutError()
    {
        const string json = """
            { "content": null, "version": 2, "comment": 29523 }
            """;
        var ctx = JsonSerializer.Deserialize<SwarmApiCommentContext>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(ctx);
        Assert.Null(ctx!.Content);
        Assert.Equal(2, ctx.Version);
        Assert.Equal(29523, ctx.Comment);
    }

    [Fact]
    public void FullCommentResponse_RealPayload_DeserializesCorrectly()
    {
        const string json = """
            {
                "error": null,
                "messages": [],
                "data": {
                    "comments": [
                        {
                            "id": 29521,
                            "topic": "reviews/1118886",
                            "context": {
                                "file": "//hopper/main/Hopper/Source/Hopper/Private/AutoPlayers/Behavior/AutomationFlowNodeLibrary.cpp",
                                "leftLine": null,
                                "rightLine": 78,
                                "content": ["+\t{", "+\t\treturn false;", "+\t}", "+", "+\tauto bIsActive = Behavior->hasStarted();"],
                                "type": "text",
                                "review": 1118886,
                                "version": "1",
                                "startLine": null,
                                "endLine": null,
                                "change": null,
                                "md5": "bd2c283a9509e54ee3de8b229559ac37",
                                "name": "AutomationFlowNodeLibrary.cpp",
                                "line": 78
                            },
                            "attachments": [],
                            "flags": [],
                            "taskState": "comment",
                            "likes": [],
                            "user": "dmateus",
                            "time": 1776966804,
                            "updated": 1777043682,
                            "edited": null,
                            "body": "nitpick: auto abuse",
                            "readBy": ["apaulinbessette"]
                        },
                        {
                            "id": 29524,
                            "topic": "reviews/1118886",
                            "context": {
                                "comment": 29523,
                                "version": 2
                            },
                            "attachments": [],
                            "flags": [],
                            "taskState": "comment",
                            "likes": [],
                            "user": "jolindquist",
                            "time": 1776974035,
                            "updated": 1776974635,
                            "edited": null,
                            "body": "oh, if all you need is the classid, just inherit from IHasClassId",
                            "readBy": [],
                            "notify": "delayed"
                        }
                    ],
                    "totalCount": 2,
                    "lastSeen": 29524
                }
            }
            """;

        var opts = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
        };

        var response = JsonSerializer.Deserialize<SwarmCommentsResponse>(json, opts);

        Assert.NotNull(response);
        SwarmApiComment[]? comments = response!.Data?.Comments;
        Assert.NotNull(comments);
        Assert.Equal(2, comments!.Length);

        // First comment: file-level with content array and string version
        Assert.Equal(29521, comments[0].Id);
        Assert.Equal("dmateus", comments[0].User);
        Assert.Equal("nitpick: auto abuse", comments[0].Body);
        SwarmApiCommentContext firstContext = Assert.IsType<SwarmApiCommentContext>(comments[0].Context);
        Assert.Equal("//hopper/main/Hopper/Source/Hopper/Private/AutoPlayers/Behavior/AutomationFlowNodeLibrary.cpp", firstContext.File);
        Assert.Equal(78, firstContext.RightLine);
        Assert.Equal(1, firstContext.Version);
        Assert.Equal(JsonValueKind.Array, firstContext.Content!.Value.ValueKind);

        // Second comment: reply with int version
        Assert.Equal(29524, comments[1].Id);
        SwarmApiCommentContext secondContext = Assert.IsType<SwarmApiCommentContext>(comments[1].Context);
        Assert.Equal(29523, secondContext.Comment);
        Assert.Equal(2, secondContext.Version);
    }

    // ──────────────────────────────────────────────────────────────
    // Edited field deserialization (polymorphic: null, bool, epoch int)
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void Comment_EditedAsEpochInt_DeserializesAsEdited()
    {
        const string json = """{ "id": 1, "body": "hello", "user": "alice", "time": 100, "edited": 1777043250 }""";
        var comment = JsonSerializer.Deserialize<SwarmApiComment>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(comment);
        Assert.True(comment!.Edited);
    }

    [Fact]
    public void Comment_EditedAsNull_DeserializesAsNotEdited()
    {
        const string json = """{ "id": 1, "body": "hello", "user": "alice", "time": 100, "edited": null }""";
        var comment = JsonSerializer.Deserialize<SwarmApiComment>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(comment);
        Assert.False(comment!.Edited);
    }

    [Fact]
    public void Comment_EditedAsBoolTrue_DeserializesAsEdited()
    {
        const string json = """{ "id": 1, "body": "hello", "user": "alice", "time": 100, "edited": true }""";
        var comment = JsonSerializer.Deserialize<SwarmApiComment>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(comment);
        Assert.True(comment!.Edited);
    }

    [Fact]
    public void Comment_EditedAsBoolFalse_DeserializesAsNotEdited()
    {
        const string json = """{ "id": 1, "body": "hello", "user": "alice", "time": 100, "edited": false }""";
        var comment = JsonSerializer.Deserialize<SwarmApiComment>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(comment);
        Assert.False(comment!.Edited);
    }

    [Fact]
    public void Comment_EditedMissing_DeserializesAsNotEdited()
    {
        const string json = """{ "id": 1, "body": "hello", "user": "alice", "time": 100 }""";
        var comment = JsonSerializer.Deserialize<SwarmApiComment>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(comment);
        Assert.False(comment!.Edited);
    }

    // ──────────────────────────────────────────────────────────────
    // Reactions mapping
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void ParseReactions_ObjectWithUsers_MapsCorrectly()
    {
        string json = "{\"1f44d\": [\"bob\", \"charlie\"], \"2764-fe0f\": [\"alice\"]}";
        JsonElement el = JsonDocument.Parse(json).RootElement;

        List<CommentReaction> reactions = CodeReviewService.ParseReactions(el, "bob");

        Assert.Equal(2, reactions.Count);
        Assert.Equal("1f44d", reactions[0].Emoji);
        Assert.Equal(2, reactions[0].Users.Count);
        Assert.True(reactions[0].HasCurrentUser);
        Assert.Equal("2764-fe0f", reactions[1].Emoji);
        Assert.Single(reactions[1].Users);
        Assert.False(reactions[1].HasCurrentUser);
    }

    [Fact]
    public void ReactionEmojis_ToImageCode_MapsLegacyAliasesAndSwarmCodes()
    {
        Assert.Equal("1f44d", ReactionEmojis.ToImageCode("thumbsup"));
        Assert.Equal("1f44e", ReactionEmojis.ToImageCode("thumbsdown"));
        Assert.Equal("2764-fe0f", ReactionEmojis.ToImageCode("heart"));
        Assert.Equal("2764-fe0f", ReactionEmojis.ToImageCode("2764"));
        Assert.Equal("1fae1", ReactionEmojis.ToImageCode("1fae1"));
    }

    [Fact]
    public void ParseReactions_EmptyArray_ReturnsEmpty()
    {
        string json = "[]";
        JsonElement el = JsonDocument.Parse(json).RootElement;

        List<CommentReaction> reactions = CodeReviewService.ParseReactions(el, "bob");

        Assert.Empty(reactions);
    }

    [Fact]
    public void ParseReactions_Null_ReturnsEmpty()
    {
        List<CommentReaction> reactions = CodeReviewService.ParseReactions(null, "bob");

        Assert.Empty(reactions);
    }

    [Fact]
    public void ParseReactions_CurrentUserNotInList_HasCurrentUserFalse()
    {
        string json = "{\"1f44d\": [\"charlie\", \"dave\"]}";
        JsonElement el = JsonDocument.Parse(json).RootElement;

        List<CommentReaction> reactions = CodeReviewService.ParseReactions(el, "bob");

        Assert.Single(reactions);
        Assert.Equal(2, reactions[0].Users.Count);
        Assert.False(reactions[0].HasCurrentUser);
    }

    [Fact]
    public void ParseReactions_CurrentUserWithDomain_HasCurrentUserTrue()
    {
        string json = "{\"1f44d\": [\"DOMAIN\\\\bob\"]}";
        JsonElement el = JsonDocument.Parse(json).RootElement;

        List<CommentReaction> reactions = CodeReviewService.ParseReactions(el, "bob");

        Assert.Single(reactions);
        Assert.True(reactions[0].HasCurrentUser);
    }

    [Fact]
    public void GroupCommentsIntoThreads_CommentWithReactions_MapsReactionCount()
    {
        string reactionsJson = "{\"1f44d\": [\"bob\", \"charlie\"]}";
        JsonElement reactionsEl = JsonDocument.Parse(reactionsJson).RootElement;

        var comments = new List<SwarmApiComment>
        {
            new()
            {
                Id = 1, User = "alice", Body = "Great work!", Time = 100, Updated = 100,
                ReactionsRaw = reactionsEl
            }
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, "bob");

        Assert.Single(threads);
        Assert.Equal(2, threads[0].RootComment.ReactionCount);
        Assert.True(threads[0].RootComment.HasCurrentUserReaction);
        Assert.Single(threads[0].RootComment.Reactions);
        Assert.Equal("1f44d", threads[0].RootComment.Reactions[0].Emoji);
    }

    [Fact]
    public void GroupCommentsIntoThreads_CommentWithNoReactions_ZeroReactionCount()
    {
        var comments = new List<SwarmApiComment>
        {
            MakeComment(1, "alice", "Just a note")
        };

        List<CodeReviewThread> threads = CodeReviewService.GroupCommentsIntoThreads(comments, "bob");

        Assert.Single(threads);
        Assert.Equal(0, threads[0].RootComment.ReactionCount);
        Assert.False(threads[0].RootComment.HasCurrentUserReaction);
        Assert.Empty(threads[0].RootComment.Reactions);
    }

    [Fact]
    public void ReviewDetail_ProjectsArray_DeserializesAsEmptyProjects()
    {
        const string json = """
        {
            "id": 479,
            "projects": []
        }
        """;

        SwarmApiReviewDetail? review = JsonSerializer.Deserialize<SwarmApiReviewDetail>(
            json,
            CreateSwarmJsonOptions());

        Assert.NotNull(review);
        Assert.NotNull(review.Projects);
        Assert.Empty(review.Projects);
    }

    [Fact]
    public void ReviewDetail_ProjectsObject_DeserializesProjectNames()
    {
        const string json = """
        {
            "id": 479,
            "projects": {
                "project-a": ["main", "release"]
            }
        }
        """;

        SwarmApiReviewDetail? review = JsonSerializer.Deserialize<SwarmApiReviewDetail>(
            json,
            CreateSwarmJsonOptions());

        Assert.NotNull(review);
        Assert.NotNull(review.Projects);
        Assert.True(review.Projects.ContainsKey("project-a"));
        Assert.Equal(["main", "release"], review.Projects["project-a"]);
    }

    [Fact]
    public void UserInfo_AvatarObject_DeserializesUrl()
    {
        const string json = """
        {
            "User": "alice",
            "avatar": {
                "url": "/avatars/alice.png"
            }
        }
        """;

        SwarmUserInfo? userInfo = JsonSerializer.Deserialize<SwarmUserInfo>(
            json,
            CreateSwarmJsonOptions());

        Assert.NotNull(userInfo);
        Assert.Equal("/avatars/alice.png", userInfo.Avatar);
    }

    private static CodeReviewService CreateService()
    {
        return CreateService(new CodeReviewStubSwarmService(), new StubPerforceService());
    }

    private static CodeReviewService CreateService(ISwarmService swarmService, StubPerforceService perforceService) =>
        new(
            Serilog.Log.Logger,
            swarmService,
            swarmService,
            swarmService,
            swarmService,
            perforceService);

    private static StubPerforceService CreateStubPerforceService() => new();

    private static JsonSerializerOptions CreateSwarmJsonOptions()
    {
        return new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
        };
    }

    // ──────────────────────────────────────────────────────────────
    // ParticipantDetail JSON parsing (polymorphic Swarm shapes)
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void ParticipantDetail_EmptyArray_ReturnsNull()
    {
        // Swarm returns [] for participants with no data (e.g. the author)
        using var doc = System.Text.Json.JsonDocument.Parse("[]");
        SwarmApiParticipantDetail? result = SwarmApiParticipantDetail.FromJsonElement(doc.RootElement);

        Assert.Null(result);
    }

    [Fact]
    public void ParticipantDetail_VoteObject_ParsesCorrectly()
    {
        // Swarm returns {"vote":{"value":1,"version":1,"isStale":false}} for voters
        string json = """{"vote":{"value":1,"version":1,"isStale":false}}""";
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        SwarmApiParticipantDetail? result = SwarmApiParticipantDetail.FromJsonElement(doc.RootElement);

        Assert.NotNull(result);
        Assert.NotNull(result.Vote);
        Assert.Null(result.Required);
        Assert.False(result.NotificationsDisabled);
    }

    [Fact]
    public void ParticipantDetail_RequiredOnly_ParsesCorrectly()
    {
        // Swarm returns {"required":true} for required reviewers with no vote
        string json = """{"required":true}""";
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        SwarmApiParticipantDetail? result = SwarmApiParticipantDetail.FromJsonElement(doc.RootElement);

        Assert.NotNull(result);
        Assert.Null(result.Vote);
        Assert.NotNull(result.Required);
    }

    [Fact]
    public void ParticipantDetail_VoteAndRequired_ParsesBoth()
    {
        string json = """{"vote":{"value":1,"version":2,"isStale":false},"required":true}""";
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        SwarmApiParticipantDetail? result = SwarmApiParticipantDetail.FromJsonElement(doc.RootElement);

        Assert.NotNull(result);
        Assert.NotNull(result.Vote);
        Assert.NotNull(result.Required);
    }

    [Fact]
    public void ParticipantDetail_NullElement_ReturnsNull()
    {
        using var doc = System.Text.Json.JsonDocument.Parse("null");
        SwarmApiParticipantDetail? result = SwarmApiParticipantDetail.FromJsonElement(doc.RootElement);

        Assert.Null(result);
    }

    // ──────────────────────────────────────────────────────────────
    // BuildDiffRequest
    // ──────────────────────────────────────────────────────────────

    // ──────────────────────────────────────────────────────────────
    // PostFileCommentAsync
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task GetReviewFilesAsync_AppliesCurrentUserReadState()
    {
        var swarm = new ReadStateSwarmService();
        var perforce = CreateStubPerforceService();
        perforce.User = "testuser";
        CodeReviewService service = CreateService(swarm, perforce);

        CodeReviewFilesResult result = await service.GetReviewFilesAsync(42, null, 1);

        CodeReviewFileChange file = Assert.Single(result.Files);
        Assert.True(file.IsRead);
    }

    [Fact]
    public async Task SetReviewFileReadAsync_DelegatesReadAndUnread()
    {
        var swarm = new ReadStateSwarmService();
        CodeReviewService service = CreateService(swarm, CreateStubPerforceService());
        var file = new CodeReviewFileChange
        {
            DepotPath = "//depot/main/foo.cpp",
            Revision = 1,
            Digest = "ABC123"
        };

        await service.SetReviewFileReadAsync(42, file, true, 3);
        await service.SetReviewFileReadAsync(42, file, false, 3);

        Assert.Equal((42, "//depot/main/foo.cpp", 3, "ABC123"), swarm.LastReadRequest);
        Assert.Equal((42, "//depot/main/foo.cpp", 3, "ABC123"), swarm.LastUnreadRequest);
    }

    [Fact]
    public async Task PostFileCommentAsync_PassesFileContextToSwarm()
    {
        var capturingStub = new CapturingSwarmService();
        CodeReviewService service = CreateService(capturingStub, CreateStubPerforceService());

        await service.PostFileCommentAsync(42, "Nice change", "//depot/main/foo.cpp", rightLine: 10, version: 3);

        Assert.NotNull(capturingStub.LastCommentRequest);
        Assert.Equal("Nice change", capturingStub.LastCommentRequest!.Body);
        Assert.Equal("//depot/main/foo.cpp", capturingStub.LastCommentRequest.File);
        Assert.Null(capturingStub.LastCommentRequest.LeftLine);
        Assert.Equal(10, capturingStub.LastCommentRequest.RightLine);
        Assert.Equal(10, capturingStub.LastCommentRequest.StartLine);
        Assert.Equal(10, capturingStub.LastCommentRequest.EndLine);
        Assert.Equal(3, capturingStub.LastCommentRequest.Version);
    }

    [Fact]
    public async Task PostFileCommentAsync_WithLeftLine_PassesLeftContextToSwarm()
    {
        var capturingStub = new CapturingSwarmService();
        CodeReviewService service = CreateService(capturingStub, CreateStubPerforceService());

        await service.PostFileCommentAsync(42, "Removed line", "//depot/main/foo.cpp", rightLine: 39, version: 3, lineSide: CodeReviewLineSide.Left);

        Assert.NotNull(capturingStub.LastCommentRequest);
        Assert.Equal(39, capturingStub.LastCommentRequest!.LeftLine);
        Assert.Null(capturingStub.LastCommentRequest.RightLine);
        Assert.Equal(39, capturingStub.LastCommentRequest.StartLine);
        Assert.Equal(39, capturingStub.LastCommentRequest.EndLine);
    }

    [Fact]
    public async Task PostFileCommentAsync_NoLineOrVersion_PassesNulls()
    {
        var capturingStub = new CapturingSwarmService();
        CodeReviewService service = CreateService(capturingStub, CreateStubPerforceService());

        await service.PostFileCommentAsync(42, "File note", "//depot/main/bar.h");

        Assert.NotNull(capturingStub.LastCommentRequest);
        Assert.Equal("File note", capturingStub.LastCommentRequest!.Body);
        Assert.Equal("//depot/main/bar.h", capturingStub.LastCommentRequest.File);
        Assert.Null(capturingStub.LastCommentRequest.RightLine);
        Assert.Null(capturingStub.LastCommentRequest.Version);
    }

    // ──────────────────────────────────────────────────────────────
    // BuildDiffRequest
    // ──────────────────────────────────────────────────────────────

    [Fact]
    public void BuildDiffRequest_BaseToShelved_ReturnsShelvedRequest()
    {
        var service = CreateService();
        var vp = new CodeReviewVersionPair
        {
            FromVersion = 0, ToVersion = 1,
            FromChange = null, ToChange = 100,
            FromPending = false, ToPending = true
        };
        var file = new CodeReviewFileChange { DepotPath = "//depot/main/foo.cpp", Action = "edit" };

        B4U.Models.DiffRequest? result = service.BuildDiffRequest(vp, file);

        Assert.NotNull(result);
        Assert.Equal(B4U.Models.DiffRequestType.PendingFile, result.Type);
        Assert.True(result.IsShelved);
        Assert.Equal("100", result.ChangeNumber);
    }

    [Fact]
    public void BuildDiffRequest_BaseToCommitted_ReturnsSubmittedRequest()
    {
        var service = CreateService();
        var vp = new CodeReviewVersionPair
        {
            FromVersion = 0, ToVersion = 1,
            FromChange = null, ToChange = 200,
            FromPending = false, ToPending = false
        };
        var file = new CodeReviewFileChange { DepotPath = "//depot/main/bar.cpp", Action = "edit" };

        B4U.Models.DiffRequest? result = service.BuildDiffRequest(vp, file);

        Assert.NotNull(result);
        Assert.Equal(B4U.Models.DiffRequestType.SubmittedChange, result.Type);
        Assert.Equal("200", result.ChangeNumber);
    }

    [Fact]
    public void BuildDiffRequest_VersionToVersion_ReturnsExplicitDiff()
    {
        var service = CreateService();
        var vp = new CodeReviewVersionPair
        {
            FromVersion = 1, ToVersion = 2,
            FromChange = 100, ToChange = 200,
            FromPending = true, ToPending = true
        };
        var file = new CodeReviewFileChange { DepotPath = "//depot/main/baz.cpp", Action = "edit" };

        B4U.Models.DiffRequest? result = service.BuildDiffRequest(vp, file);

        Assert.NotNull(result);
        Assert.Equal(B4U.Models.DiffRequestType.Explicit, result.Type);
        Assert.Equal("//depot/main/baz.cpp@=100", result.LeftSpec);
        Assert.Equal("//depot/main/baz.cpp@=200", result.RightSpec);
    }

    [Fact]
    public void BuildDiffRequest_BinaryFile_ReturnsNull()
    {
        var service = CreateService();
        var vp = new CodeReviewVersionPair
        {
            FromVersion = 0, ToVersion = 1,
            FromChange = null, ToChange = 100,
            ToPending = true
        };
        var file = new CodeReviewFileChange { DepotPath = "//depot/main/image.png", Action = "edit", IsBinary = true };

        B4U.Models.DiffRequest? result = service.BuildDiffRequest(vp, file);

        Assert.Null(result);
    }

    [Fact]
    public void BuildDiffRequest_VersionToVersion_CommittedSpecs()
    {
        var service = CreateService();
        var vp = new CodeReviewVersionPair
        {
            FromVersion = 1, ToVersion = 2,
            FromChange = 100, ToChange = 200,
            FromPending = false, ToPending = false
        };
        var file = new CodeReviewFileChange { DepotPath = "//depot/main/f.cpp", Action = "edit" };

        B4U.Models.DiffRequest? result = service.BuildDiffRequest(vp, file);

        Assert.NotNull(result);
        Assert.Equal("//depot/main/f.cpp@100", result.LeftSpec);
        Assert.Equal("//depot/main/f.cpp@200", result.RightSpec);
    }
}

/// <summary>
/// Minimal stub for ISwarmService — not called by the methods under test.
/// Placed at file scope so it can be reused by other code-review test classes.
/// </summary>
/// <summary>
/// Capturing stub that records the last PostReviewCommentAsync request for assertion.
/// </summary>
internal sealed class CapturingSwarmService : CodeReviewStubSwarmService
{
    public SwarmPostCommentRequest? LastCommentRequest { get; private set; }

    public override Task<SwarmApiComment?> PostReviewCommentAsync(int reviewId, SwarmPostCommentRequest request)
    {
        LastCommentRequest = request;
        return Task.FromResult<SwarmApiComment?>(new SwarmApiComment
        {
            Id = 999,
            Body = request.Body,
            User = "testuser",
            Updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        });
    }
}

internal sealed class ReadStateSwarmService : CodeReviewStubSwarmService
{
    public (int ReviewId, string DepotFile, int Version, string Digest)? LastReadRequest { get; private set; }
    public (int ReviewId, string DepotFile, int Version, string Digest)? LastUnreadRequest { get; private set; }

    public override Task<SwarmFilesResult> GetReviewFilesAsync(int reviewId, int? fromVersion = null, int? toVersion = null)
    {
        return Task.FromResult(new SwarmFilesResult
        {
            Files =
            [
                new SwarmApiFileEntry
                {
                    DepotFile = "//depot/main/foo.cpp",
                    Action = "edit",
                    Type = "text",
                    Rev = 1,
                    Digest = "ABC123"
                }
            ]
        });
    }

    public override Task<IReadOnlyList<SwarmFileReadState>> GetReviewFileReadStatesAsync(int reviewId)
    {
        return Task.FromResult<IReadOnlyList<SwarmFileReadState>>(
        [
            new SwarmFileReadState
            {
                Review = reviewId,
                DepotFile = "//depot/main/foo.cpp",
                ReadBy = new Dictionary<string, SwarmFileReadByEntry>(StringComparer.OrdinalIgnoreCase)
                {
                    ["testuser"] = new() { Version = 1, Digest = "ABC123" }
                }
            }
        ]);
    }

    public override Task<bool> MarkReviewFileReadAsync(int reviewId, string depotFile, int version, string digest)
    {
        LastReadRequest = (reviewId, depotFile, version, digest);
        return Task.FromResult(true);
    }

    public override Task<bool> MarkReviewFileUnreadAsync(int reviewId, string depotFile, int version, string digest)
    {
        LastUnreadRequest = (reviewId, depotFile, version, digest);
        return Task.FromResult(true);
    }
}

internal class CodeReviewStubSwarmService : ISwarmService
{
    public bool IsConfigured => false;
    public string? ServerUrl => null;
    public Task ResetForConnectionChangeAsync() => Task.CompletedTask;
    public Task RefreshConfigurationAsync() => Task.CompletedTask;
    public Task<SwarmReviewStatus?> GetReviewStatusForChangeAsync(string changeId) => Task.FromResult<SwarmReviewStatus?>(null);
    public Task<List<SwarmReview>> GetReviewsForChangeAsync(string changeId) => Task.FromResult(new List<SwarmReview>());
    public Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesAsync(IEnumerable<string> changeIds) => Task.FromResult(new Dictionary<string, SwarmReviewStatus?>());
    public Task<Dictionary<string, SwarmReviewStatus?>> GetReviewStatusesForAuthorAsync(IEnumerable<string> changeIds, string? author) => Task.FromResult(new Dictionary<string, SwarmReviewStatus?>());
    public Task<SwarmReview?> CreateReviewAsync(string changeId, string description, List<string>? reviewers = null) => Task.FromResult<SwarmReview?>(null);
    public Task<SwarmReview?> UpdateReviewAsync(int reviewId, string changeId, string? description = null) => Task.FromResult<SwarmReview?>(null);
    public Task<bool> AddReviewersAsync(int reviewId, List<string> reviewers, bool required = false) => Task.FromResult(false);
    public Task<bool> ApproveReviewAsync(int reviewId, string? comment = null) => Task.FromResult(false);
    public Task<bool> RejectReviewAsync(int reviewId) => Task.FromResult(false);
    public Task<bool> RequestRevisionsAsync(int reviewId, string comment) => Task.FromResult(false);
    public Task<bool> ArchiveReviewAsync(int reviewId) => Task.FromResult(false);
    public void OpenReviewInBrowser(int reviewId) { }
    public void OpenChangeInBrowser(string changeId) { }
    public void OpenFileInBrowser(string depotPath) { }
    public Task<List<string>> GetProjectsAsync() => Task.FromResult(new List<string>());
    public Task<List<string>> GetGroupsAsync() => Task.FromResult(new List<string>());
    public Task<SwarmReviewListResult> ListReviewsAsync(SwarmReviewListQuery query) => Task.FromResult(new SwarmReviewListResult());
    public Task<SwarmApiReviewDetail?> GetReviewDetailAsync(int reviewId) => Task.FromResult<SwarmApiReviewDetail?>(null);
    public virtual Task<SwarmFilesResult> GetReviewFilesAsync(int reviewId, int? fromVersion = null, int? toVersion = null) => Task.FromResult(new SwarmFilesResult());
    public Task<List<string>> GetReviewFileReadByAsync(int reviewId) => Task.FromResult(new List<string>());
    public virtual Task<IReadOnlyList<SwarmFileReadState>> GetReviewFileReadStatesAsync(int reviewId) => Task.FromResult<IReadOnlyList<SwarmFileReadState>>([]);
    public virtual Task<bool> MarkReviewFileReadAsync(int reviewId, string depotFile, int version, string digest) => Task.FromResult(false);
    public virtual Task<bool> MarkReviewFileUnreadAsync(int reviewId, string depotFile, int version, string digest) => Task.FromResult(false);
    public Task<List<SwarmApiActivity>> GetReviewActivityAsync(int reviewId) => Task.FromResult(new List<SwarmApiActivity>());
    public Task<List<SwarmApiComment>> GetReviewCommentsAsync(int reviewId) => Task.FromResult(new List<SwarmApiComment>());
    public virtual Task<SwarmApiComment?> PostReviewCommentAsync(int reviewId, SwarmPostCommentRequest request) => Task.FromResult<SwarmApiComment?>(null);
    public Task<SwarmApiComment?> ReplyToCommentAsync(int reviewId, int parentCommentId, string body) => Task.FromResult<SwarmApiComment?>(null);
    public Task<bool> EditCommentAsync(int commentId, string? body, string? taskState = null) => Task.FromResult(false);
    public Task<bool> DeleteCommentAsync(int commentId) => Task.FromResult(false);
    public Task<bool> AddCommentReactionAsync(int commentId, string emoji, string username) => Task.FromResult(false);
    public Task<bool> RemoveCommentReactionAsync(int commentId, string emoji, string username) => Task.FromResult(false);
    public Task<List<SwarmApiTransition>> GetReviewTransitionsAsync(int reviewId) => Task.FromResult(new List<SwarmApiTransition>());
    public Task<bool> UpdateReviewDescriptionAsync(int reviewId, string description) => Task.FromResult(false);
    public Task<bool> UpdateReviewParticipantsAsync(int reviewId, List<string> addUsers, List<string>? removeUsers = null, bool required = false) => Task.FromResult(false);
    public Task<bool> AppendChangeToReviewAsync(int reviewId, string changeId) => Task.FromResult(false);
    public Task<bool> ReplaceReviewChangeAsync(int reviewId, string changeId) => Task.FromResult(false);
    public Task<bool> JoinReviewAsync(int reviewId) => Task.FromResult(false);
    public Task<bool> LeaveReviewAsync(int reviewId) => Task.FromResult(false);
    public virtual Task<bool> VoteOnReviewAsync(int reviewId, string vote, int? version = null) => Task.FromResult(false);
    public Task<SwarmUserInfo?> GetUserInfoAsync(string username) => Task.FromResult<SwarmUserInfo?>(null);
}
