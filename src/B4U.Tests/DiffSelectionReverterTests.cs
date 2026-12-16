using B4U.Common;
using B4U.Perforce.Models;

namespace B4U.Tests;

public sealed class DiffSelectionReverterTests
{
    [Fact]
    public void PlanRevert_UsesDisplayedDiffLineNumbers_WhenFileHeadersAreHidden()
    {
        var diff = new FileDiff
        {
            IsDiff2 = false,
            Text = """
--- //depot/main/file.txt	2026-04-21 10:00:00 +0000
+++ C:\ws\file.txt	2026-04-21 10:00:00 +0000
@@ -1,2 +1,3 @@
 a
+added
 b
"""
        };
        FileDiff planningDiff = DiffSelectionReverter.CreatePlanningDiff(diff);

        List<DiffSelectionReverter.TextEdit> edits = DiffSelectionReverter.PlanRevert(
            planningDiff,
            (3, 3),
            ["a", "b"],
            ["a", "added", "b"]);
        string[] updated = DiffSelectionReverter.ApplyEdits(["a", "added", "b"], edits);

        Assert.Equal(["a", "b"], updated);
    }

    [Fact]
    public void PlanRevert_PureAddition_RemovesSelectedCurrentLine()
    {
        var diff = new FileDiff
        {
            Text = """
@@ -1,2 +1,3 @@
 a
+added
 b
"""
        };

        Assert.False(DiffSelectionReverter.SelectionRequiresBaseContent(diff, (3, 3)));

        List<DiffSelectionReverter.TextEdit> edits = DiffSelectionReverter.PlanRevert(
            diff,
            (3, 3),
            ["a", "b"],
            ["a", "added", "b"]);
        string[] updated = DiffSelectionReverter.ApplyEdits(["a", "added", "b"], edits);

        Assert.Equal(["a", "b"], updated);
    }

    [Fact]
    public void PlanRevert_FirstDeletedLine_RestoresFirstBaseLine()
    {
        var diff = new FileDiff
        {
            Text = """
@@ -1,2 +1,1 @@
-first
 second
"""
        };

        List<DiffSelectionReverter.TextEdit> edits = DiffSelectionReverter.PlanRevert(
            diff,
            (2, 2),
            ["first", "second"],
            ["second"]);
        string[] updated = DiffSelectionReverter.ApplyEdits(["second"], edits);

        Assert.Equal(["first", "second"], updated);
    }

    [Fact]
    public void PlanRevert_RepeatedDeletedBlankLine_RestoresSelectedOccurrence()
    {
        var diff = new FileDiff
        {
            Text = """
@@ -1,5 +1,2 @@
-RenderParameters.ViewMatrix = View.ViewMatrices.ViewMatrix;
-
 RenderParameters.ProjMatrix = View.ViewMatrices.ProjMatrix;
-
 RenderParameters.DepthTexture = SceneContext.GetSceneDepthSurface()->GetTexture2D();
"""
        };

        List<DiffSelectionReverter.TextEdit> edits = DiffSelectionReverter.PlanRevert(
            diff,
            (5, 5),
            [
                "RenderParameters.ViewMatrix = View.ViewMatrices.ViewMatrix;",
                "",
                "RenderParameters.ProjMatrix = View.ViewMatrices.ProjMatrix;",
                "",
                "RenderParameters.DepthTexture = SceneContext.GetSceneDepthSurface()->GetTexture2D();"
            ],
            [
                "RenderParameters.ProjMatrix = View.ViewMatrices.ProjMatrix;",
                "RenderParameters.DepthTexture = SceneContext.GetSceneDepthSurface()->GetTexture2D();"
            ]);
        string[] updated = DiffSelectionReverter.ApplyEdits(
            [
                "RenderParameters.ProjMatrix = View.ViewMatrices.ProjMatrix;",
                "RenderParameters.DepthTexture = SceneContext.GetSceneDepthSurface()->GetTexture2D();"
            ],
            edits);

        Assert.Equal(
            [
                "RenderParameters.ProjMatrix = View.ViewMatrices.ProjMatrix;",
                "",
                "RenderParameters.DepthTexture = SceneContext.GetSceneDepthSurface()->GetTexture2D();"
            ],
            updated);
    }

    [Fact]
    public void PlanRevert_DeleteBeforeAdditions_InsertsRestoredLineBeforeAddedBlock()
    {
        var diff = new FileDiff
        {
            Text = """
@@ -1,7 +1,9 @@
 {"gamma", "field-1", 18.3, 1710000500, true, 0.0},
 {"alpha", "lab-a", 21.9, 1710000600, true, 0.1},
 {"gamma", "field-2", 18.6, 1710000700, true, 0.0},
 {"beta", "lab-b", 20.0, 1710000800, true, -0.2},
 {"delta", "warehouse", 17.4, 1710000900, true, 0.3},
-{"delta", "warehouse", 17.1, 1710001000, true, 0.3}
+{"delta", "warehouse", 17.1, 1710001000, true, 0.3},
+{"alpha", "lab-c", 22.4, 1710001100, true, -0.1},
+{"epsilon", "field-3", 16.8, 1710001200, true, 0.5}
 };
"""
        };

        List<DiffSelectionReverter.TextEdit> edits = DiffSelectionReverter.PlanRevert(
            diff,
            (7, 7),
            [
                "{\"gamma\", \"field-1\", 18.3, 1710000500, true, 0.0},",
                "{\"alpha\", \"lab-a\", 21.9, 1710000600, true, 0.1},",
                "{\"gamma\", \"field-2\", 18.6, 1710000700, true, 0.0},",
                "{\"beta\", \"lab-b\", 20.0, 1710000800, true, -0.2},",
                "{\"delta\", \"warehouse\", 17.4, 1710000900, true, 0.3},",
                "{\"delta\", \"warehouse\", 17.1, 1710001000, true, 0.3}",
                "};",
            ],
            [
                "{\"gamma\", \"field-1\", 18.3, 1710000500, true, 0.0},",
                "{\"alpha\", \"lab-a\", 21.9, 1710000600, true, 0.1},",
                "{\"gamma\", \"field-2\", 18.6, 1710000700, true, 0.0},",
                "{\"beta\", \"lab-b\", 20.0, 1710000800, true, -0.2},",
                "{\"delta\", \"warehouse\", 17.4, 1710000900, true, 0.3},",
                "{\"delta\", \"warehouse\", 17.1, 1710001000, true, 0.3},",
                "{\"alpha\", \"lab-c\", 22.4, 1710001100, true, -0.1},",
                "{\"epsilon\", \"field-3\", 16.8, 1710001200, true, 0.5}",
                "};",
            ]);
        string[] updated = DiffSelectionReverter.ApplyEdits(
            [
                "{\"gamma\", \"field-1\", 18.3, 1710000500, true, 0.0},",
                "{\"alpha\", \"lab-a\", 21.9, 1710000600, true, 0.1},",
                "{\"gamma\", \"field-2\", 18.6, 1710000700, true, 0.0},",
                "{\"beta\", \"lab-b\", 20.0, 1710000800, true, -0.2},",
                "{\"delta\", \"warehouse\", 17.4, 1710000900, true, 0.3},",
                "{\"delta\", \"warehouse\", 17.1, 1710001000, true, 0.3},",
                "{\"alpha\", \"lab-c\", 22.4, 1710001100, true, -0.1},",
                "{\"epsilon\", \"field-3\", 16.8, 1710001200, true, 0.5}",
                "};",
            ],
            edits);

        Assert.Equal(
            [
                "{\"gamma\", \"field-1\", 18.3, 1710000500, true, 0.0},",
                "{\"alpha\", \"lab-a\", 21.9, 1710000600, true, 0.1},",
                "{\"gamma\", \"field-2\", 18.6, 1710000700, true, 0.0},",
                "{\"beta\", \"lab-b\", 20.0, 1710000800, true, -0.2},",
                "{\"delta\", \"warehouse\", 17.4, 1710000900, true, 0.3},",
                "{\"delta\", \"warehouse\", 17.1, 1710001000, true, 0.3}",
                "{\"delta\", \"warehouse\", 17.1, 1710001000, true, 0.3},",
                "{\"alpha\", \"lab-c\", 22.4, 1710001100, true, -0.1},",
                "{\"epsilon\", \"field-3\", 16.8, 1710001200, true, 0.5}",
                "};",
            ],
            updated);
    }

    [Fact]
    public void PlanRevert_AdjacentDeleteAndAdd_ReplacesSelectedAdditionWithBaseLine()
    {
        var diff = new FileDiff
        {
            Text = """
@@ -1,3 +1,3 @@
 void sortByTimestamp() {
-    return std::tie(lhs.timestamp, lhs.sensorId) < std::tie(rhs.timestamp, rhs.sensorId);
+    return std::tie(lhs.timestamp, lhs.sensorId, lhs.location) < std::tie(rhs.timestamp, rhs.sensorId, rhs.location);
 }
"""
        };

        List<DiffSelectionReverter.TextEdit> edits = DiffSelectionReverter.PlanRevert(
            diff,
            (3, 4),
            [
                "void sortByTimestamp() {",
                "    return std::tie(lhs.timestamp, lhs.sensorId) < std::tie(rhs.timestamp, rhs.sensorId);",
                "}"
            ],
            [
                "void sortByTimestamp() {",
                "    return std::tie(lhs.timestamp, lhs.sensorId, lhs.location) < std::tie(rhs.timestamp, rhs.sensorId, rhs.location);",
                "}"
            ]);
        string[] updated = DiffSelectionReverter.ApplyEdits(
            [
                "void sortByTimestamp() {",
                "    return std::tie(lhs.timestamp, lhs.sensorId, lhs.location) < std::tie(rhs.timestamp, rhs.sensorId, rhs.location);",
                "}"
            ],
            edits);

        Assert.Equal(
            [
                "void sortByTimestamp() {",
                "    return std::tie(lhs.timestamp, lhs.sensorId) < std::tie(rhs.timestamp, rhs.sensorId);",
                "}"
            ],
            updated);
    }
}
