using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using B4U.Models.CodeReview;
using B4U.ViewModels.Tools.CodeReview;

namespace B4U.Tests;

/// <summary>
/// Tests for DiffCommentOverlayViewModel: review context management,
/// line comment grouping, composer state, and commented line tracking.
/// </summary>
public sealed class DiffCommentOverlayViewModelTests
{
    [Fact]
    public void HasReviewContext_FalseByDefault()
    {
        var vm = CreateViewModel();
        Assert.False(vm.HasReviewContext);
    }

    [Fact]
    public void SetReviewContext_SetsHasReviewContext()
    {
        var vm = CreateViewModel();
        vm.SetReviewContext(CreateContext());
        Assert.True(vm.HasReviewContext);
    }

    [Fact]
    public void ClearReviewContext_ResetsState()
    {
        var vm = CreateViewModel();
        vm.SetReviewContext(CreateContext());
        vm.OpenComposerAtLine(10);

        vm.ClearReviewContext();

        Assert.False(vm.HasReviewContext);
        Assert.False(vm.IsComposerOpen);
        Assert.Null(vm.ComposerLine);
        Assert.Null(vm.ComposerAnchor);
    }

    [Fact]
    public void OpenComposerAtLine_SetsComposerState()
    {
        var vm = CreateViewModel();
        vm.SetReviewContext(CreateContext());

        vm.OpenComposerAtLine(42);

        Assert.True(vm.IsComposerOpen);
        Assert.Equal(42, vm.ComposerLine);
        Assert.Equal(new CodeReviewLineAnchor(CodeReviewLineSide.Right, 42), vm.ComposerAnchor);
        Assert.Equal("added/right line 42", vm.ComposerTargetLabel);
        Assert.Equal(string.Empty, vm.ComposerBody);
    }

    [Fact]
    public void OpenComposerAtLine_WithLeftAnchor_SetsComposerTargetLabel()
    {
        var vm = CreateViewModel();
        vm.SetReviewContext(CreateContext());

        vm.OpenComposerAtLine(new CodeReviewLineAnchor(CodeReviewLineSide.Left, 39));

        Assert.True(vm.IsComposerOpen);
        Assert.Equal(39, vm.ComposerLine);
        Assert.Equal(new CodeReviewLineAnchor(CodeReviewLineSide.Left, 39), vm.ComposerAnchor);
        Assert.Equal("removed/left line 39", vm.ComposerTargetLabel);
    }

    [Fact]
    public void OpenComposerAtLine_WithoutContext_DoesNothing()
    {
        var vm = CreateViewModel();
        vm.OpenComposerAtLine(10);

        Assert.False(vm.IsComposerOpen);
        Assert.Null(vm.ComposerLine);
    }

    [Fact]
    public void GetCommentedLineAnchors_ReturnsCorrectSet()
    {
        var vm = CreateViewModel();
        var threads = new List<CodeReviewThread>
        {
            CreateThread(rightLine: 5),
            CreateThread(rightLine: 15),
            CreateThread(rightLine: 5),  // duplicate line
            CreateThread(leftLine: 39),
            CreateThread(rightLine: null) // no line anchor
        };

        vm.SetReviewContext(CreateContext(threads));

        HashSet<CodeReviewLineAnchor> lines = vm.GetCommentedLineAnchors();

        Assert.Equal(3, lines.Count);
        Assert.Contains(new CodeReviewLineAnchor(CodeReviewLineSide.Right, 5), lines);
        Assert.Contains(new CodeReviewLineAnchor(CodeReviewLineSide.Right, 15), lines);
        Assert.Contains(new CodeReviewLineAnchor(CodeReviewLineSide.Left, 39), lines);
    }

    [Fact]
    public void LineComments_GroupedByRightLine_SortedAscending()
    {
        var vm = CreateViewModel();
        var threads = new List<CodeReviewThread>
        {
            CreateThread(rightLine: 20),
            CreateThread(rightLine: 5),
            CreateThread(rightLine: 20),
            CreateThread(rightLine: 10)
        };

        vm.SetReviewContext(CreateContext(threads));

        Assert.Equal(3, vm.LineComments.Count);
        Assert.Equal(5, vm.LineComments[0].RightLine);
        Assert.Equal(10, vm.LineComments[1].RightLine);
        Assert.Equal(20, vm.LineComments[2].RightLine);
        Assert.Equal(2, vm.LineComments[2].Threads.Count); // two threads on line 20
    }

    [Fact]
    public void ToggleLineComments_ExpandsAndCollapses()
    {
        var vm = CreateViewModel();
        var threads = new List<CodeReviewThread>
        {
            CreateThread(rightLine: 10)
        };
        vm.SetReviewContext(CreateContext(threads));

        Assert.Null(vm.ExpandedGroup);

        vm.ToggleLineComments(10);
        Assert.NotNull(vm.ExpandedGroup);
        Assert.Equal(10, vm.ExpandedGroup!.RightLine);

        vm.ToggleLineComments(10);
        Assert.Null(vm.ExpandedGroup);
    }

    [Fact]
    public void ToggleLineComments_NonexistentLine_DoesNothing()
    {
        var vm = CreateViewModel();
        vm.SetReviewContext(CreateContext());

        vm.ToggleLineComments(999);
        Assert.Null(vm.ExpandedGroup);
    }

    // ──────────────────────────────────────────────────────────────
    // Helpers
    // ──────────────────────────────────────────────────────────────

    private static DiffCommentOverlayViewModel CreateViewModel()
    {
        return new DiffCommentOverlayViewModel(Serilog.Log.Logger);
    }

    private static DiffReviewContext CreateContext(IReadOnlyList<CodeReviewThread>? threads = null)
    {
        return new DiffReviewContext
        {
            ReviewId = 100,
            DepotFile = "//depot/main/foo.cs",
            Version = 1,
            FileThreads = threads ?? [],
            PostCommentAsync = (body, line) => Task.FromResult<CodeReviewComment?>(
                new CodeReviewComment { CommentId = 999, Body = body, Author = "tester" }),
            RefreshAsync = () => Task.CompletedTask
        };
    }

    private static CodeReviewThread CreateThread(int? rightLine = null, int? leftLine = null, string body = "test comment")
    {
        return new CodeReviewThread
        {
            ThreadId = rightLine ?? leftLine ?? 0,
            LeftLine = leftLine,
            RightLine = rightLine,
            FilePath = "//depot/main/foo.cs",
            RootComment = new CodeReviewComment
            {
                CommentId = rightLine ?? leftLine ?? 0,
                Body = body,
                Author = "reviewer"
            }
        };
    }
}
