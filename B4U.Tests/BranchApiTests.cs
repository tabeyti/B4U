using System.Text.Json;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using Serilog;

namespace B4U.Tests;

/// <summary>
/// Tests for branch-related P4 record parsing (Milestone 1).
/// </summary>
public sealed class BranchApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
    };

    private static readonly ILogger Logger = new LoggerConfiguration().CreateLogger();

    // ── BranchRecord (p4 branches) ──────────────────────────────────────

    [Fact]
    public void BranchRecord_ParsesFromJson()
    {
        const string output = """
{"branch":"depot-main-to-upgrade","owner":"iloveu","update":"1677618857","access":"1677618857","description":""}
{"branch":"plugins-coolplugin-to-depot-main","owner":"jpickles","update":"1744757229","access":"1744757229","description":"Auto-merge plugins"}
""";

        IReadOnlyList<BranchRecord> records = PerforceJsonRecordParser.ParseRecords<BranchRecord>(
            output, JsonOptions, Logger, nameof(BranchRecord_ParsesFromJson));

        Assert.Equal(2, records.Count);

        Assert.Equal("depot-main-to-upgrade", records[0].Branch);
        Assert.Equal("iloveu", records[0].Owner);
        Assert.Equal(1677618857, records[0].Update);
        Assert.Equal(string.Empty, records[0].Description);

        Assert.Equal("plugins-coolplugin-to-depot-main", records[1].Branch);
        Assert.Equal("jpickles", records[1].Owner);
        Assert.Equal("Auto-merge plugins", records[1].Description);
    }

    [Fact]
    public void BranchRecord_DateTimeConversion()
    {
        var record = new BranchRecord { Update = 1677618857, Access = 1677618857 };

        // 2023-02-28 ~21:14 UTC
        Assert.Equal(2023, record.UpdateDateTime.Year);
        Assert.Equal(2, record.UpdateDateTime.Month);
        Assert.Equal(2023, record.AccessDateTime.Year);
    }

    // ── BranchSpecRecord (p4 branch -o) ─────────────────────────────────

    [Fact]
    public void BranchSpecRecord_IsLocked_WhenLocked()
    {
        var spec = new BranchSpecRecord { Options = "locked" };
        Assert.True(spec.IsLocked);
    }

    [Fact]
    public void BranchSpecRecord_IsNotLocked_WhenUnlocked()
    {
        var spec = new BranchSpecRecord { Options = "unlocked" };
        Assert.False(spec.IsLocked);
    }

    [Fact]
    public void BranchSpecRecord_IsNotLocked_WhenEmpty()
    {
        var spec = new BranchSpecRecord { Options = "" };
        Assert.False(spec.IsLocked);
    }

    [Fact]
    public void BranchSpecRecord_ViewMappings_ParsedFromViewText()
    {
        var spec = new BranchSpecRecord
        {
            ViewText = "//depot/main/... //depot/upgrade/...\n//plugins/... //plugins-upgrade/..."
        };

        IReadOnlyList<BranchViewMapping> mappings = spec.ViewMappings;
        Assert.Equal(2, mappings.Count);
        Assert.Equal("//depot/main/...", mappings[0].LeftPath);
        Assert.Equal("//depot/upgrade/...", mappings[0].RightPath);
        Assert.False(mappings[0].IsExclusion);
        Assert.Equal("//plugins/...", mappings[1].LeftPath);
        Assert.Equal("//plugins-upgrade/...", mappings[1].RightPath);
    }

    // ── BranchViewMapping ───────────────────────────────────────────────

    [Fact]
    public void BranchViewMapping_ParsesExclusion()
    {
        IReadOnlyList<BranchViewMapping> mappings = BranchViewMapping.ParseViewText(
            "-//depot/main/exclude/... //depot/rel/exclude/...");

        Assert.Single(mappings);
        Assert.True(mappings[0].IsExclusion);
        Assert.Equal("//depot/main/exclude/...", mappings[0].LeftPath);
        Assert.Equal("//depot/rel/exclude/...", mappings[0].RightPath);
    }

    [Fact]
    public void BranchViewMapping_ParsesMultiLineWithMixedExclusions()
    {
        const string viewText = """
            //otherplugins/... //otherplugins/...
            //plugins/... //plugins/...
            -//plugins/excluded/... //plugins/excluded/...
            //some tools/... //some tools/...
            """;

        IReadOnlyList<BranchViewMapping> mappings = BranchViewMapping.ParseViewText(viewText);

        Assert.Equal(4, mappings.Count);
        Assert.False(mappings[0].IsExclusion);
        Assert.False(mappings[1].IsExclusion);
        Assert.True(mappings[2].IsExclusion);
        Assert.Equal("//plugins/excluded/...", mappings[2].LeftPath);
        Assert.False(mappings[3].IsExclusion);
    }

    [Fact]
    public void BranchViewMapping_EmptyViewText_ReturnsEmpty()
    {
        Assert.Empty(BranchViewMapping.ParseViewText(""));
        Assert.Empty(BranchViewMapping.ParseViewText(null!));
        Assert.Empty(BranchViewMapping.ParseViewText("   "));
    }

    [Fact]
    public void BranchViewMapping_ToViewLine_Roundtrips()
    {
        var mapping = new BranchViewMapping
        {
            LeftPath = "//depot/main/...",
            RightPath = "//depot/rel/...",
            IsExclusion = false
        };
        Assert.Equal("//depot/main/... //depot/rel/...", mapping.ToViewLine());

        var exclusion = new BranchViewMapping
        {
            LeftPath = "//depot/main/test/...",
            RightPath = "//depot/rel/test/...",
            IsExclusion = true
        };
        Assert.Equal("-//depot/main/test/... //depot/rel/test/...", exclusion.ToViewLine());
    }

    // ── InterchangeRecord (p4 interchanges) ─────────────────────────────

    [Fact]
    public void InterchangeRecord_ParsesFromJson()
    {
        const string output = """
{"change":"12345","user":"alice","time":"1714000000","client":"alice-ws","desc":"Fix build break"}
{"change":"12346","user":"bob","time":"1714003600","client":"bob-ws","desc":"Update assets"}
""";

        IReadOnlyList<InterchangeRecord> records = PerforceJsonRecordParser.ParseRecords<InterchangeRecord>(
            output, JsonOptions, Logger, nameof(InterchangeRecord_ParsesFromJson));

        Assert.Equal(2, records.Count);
        Assert.Equal("12345", records[0].Change);
        Assert.Equal("alice", records[0].User);
        Assert.Equal("Fix build break", records[0].Desc);
        Assert.Equal("12346", records[1].Change);
        Assert.Equal("bob", records[1].User);
    }

    [Fact]
    public void InterchangeRecord_DateTimeConversion()
    {
        var record = new InterchangeRecord { Time = 1714000000 };
        // 2024-04-25 UTC
        Assert.Equal(2024, record.DateTime.Year);
        Assert.Equal(4, record.DateTime.Month);
    }

    // ── IntegratedRecord (p4 integrated) ────────────────────────────────

    [Fact]
    public void IntegratedRecord_ParsesFromJson()
    {
        const string output = """
{"fromFile":"//depot/main/file.c","fromRev":"3","toFile":"//depot/rel/file.c","toRev":"2","how":"copy from","change":"700"}
""";

        IReadOnlyList<IntegratedRecord> records = PerforceJsonRecordParser.ParseRecords<IntegratedRecord>(
            output, JsonOptions, Logger, nameof(IntegratedRecord_ParsesFromJson));

        Assert.Single(records);
        Assert.Equal("//depot/main/file.c", records[0].FromFile);
        Assert.Equal("3", records[0].FromRev);
        Assert.Equal("//depot/rel/file.c", records[0].ToFile);
        Assert.Equal("2", records[0].ToRev);
        Assert.Equal("copy from", records[0].How);
        Assert.Equal("700", records[0].Change);
    }

    // ── IntegratePreviewRecord (p4 integrate -n) ────────────────────────

    [Fact]
    public void IntegratePreviewRecord_ParsesFromJson()
    {
        const string output = """
{"depotFile":"//depot/rel/file.c","action":"integrate","fromFile":"//depot/main/file.c","startFromRev":"3","endFromRev":"5"}
{"depotFile":"//depot/rel/new.c","action":"branch","fromFile":"//depot/main/new.c","startFromRev":"","endFromRev":"1"}
""";

        IReadOnlyList<IntegratePreviewRecord> records = PerforceJsonRecordParser.ParseRecords<IntegratePreviewRecord>(
            output, JsonOptions, Logger, nameof(IntegratePreviewRecord_ParsesFromJson));

        Assert.Equal(2, records.Count);
        Assert.Equal("//depot/rel/file.c", records[0].DepotFile);
        Assert.Equal("integrate", records[0].Action);
        Assert.Equal("3", records[0].StartFromRev);
        Assert.Equal("5", records[0].EndFromRev);

        Assert.Equal("branch", records[1].Action);
        Assert.Equal("//depot/main/new.c", records[1].FromFile);
    }

    // ── IstatRecord (p4 istat) ──────────────────────────────────────────

    [Fact]
    public void IstatRecord_ComputedProperties()
    {
        var record = new IstatRecord
        {
            Stream = "//project/dev",
            Parent = "//project/main",
            ParentType = "mainline",
            FromParentMergeStatus = "",
            ToParentCopyStatus = null,
            FirmerThanParent = null
        };

        Assert.True(record.CanMergeFromParent);
        Assert.False(record.CanCopyToParent);
        Assert.False(record.CanMergeToParent);
        Assert.False(record.CanCopyFromParent);
        Assert.False(record.IsFirmerThanParent);
    }

    [Fact]
    public void IstatRecord_AllActionsAvailable()
    {
        var record = new IstatRecord
        {
            ToParentMergeStatus = "",
            ToParentCopyStatus = "",
            FromParentMergeStatus = "",
            FromParentCopyStatus = "",
            FirmerThanParent = ""
        };

        Assert.True(record.CanMergeToParent);
        Assert.True(record.CanCopyToParent);
        Assert.True(record.CanMergeFromParent);
        Assert.True(record.CanCopyFromParent);
        Assert.True(record.IsFirmerThanParent);
    }
}
