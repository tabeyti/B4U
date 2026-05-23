using B4U.Perforce;
using B4U.Perforce.Records;

namespace B4U.Tests;

public sealed class LabelSpecParsingTests
{
    [Fact]
    public void ParseLabelSpec_ReadsExpectedFields()
    {
        const string raw = """
Label: rel-2026.05
Update: 2026/05/23 10:00:00
Access: 2026/05/23 10:15:00
Owner: alice
Description:
	release label
	with multiline desc
Options: unlocked noautoreload
Revision: @12345
ServerID: edge-01
View:
	//depot/main/...
	//depot/tools/...
""";

        LabelSpecRecord spec = PerforceServiceExtensions.ParseLabelSpec(raw);

        Assert.Equal("rel-2026.05", spec.Label);
        Assert.Equal("alice", spec.Owner);
        Assert.Equal("unlocked noautoreload", spec.Options);
        Assert.Equal("@12345", spec.Revision);
        Assert.Equal("edge-01", spec.ServerId);
        Assert.Equal(
            "release label\nwith multiline desc",
            spec.Description.Replace("\r\n", "\n", StringComparison.Ordinal));
        Assert.Equal(
            "//depot/main/...\n//depot/tools/...",
            spec.ViewText.Replace("\r\n", "\n", StringComparison.Ordinal));
        Assert.Equal(raw, spec.RawText);
    }

    [Fact]
    public void UpdateLabelSpecText_PreservesUnknownFieldsAndUpdatesKnownOnes()
    {
        const string original = """
Label: old-label
Update: 2026/05/23 10:00:00
Access: 2026/05/23 10:15:00
Owner: old-owner
Description:
	old description
Options: unlocked noautoreload
Revision:
ServerID:
CustomField: preserve-me
View:
	//depot/main/...
""";

        var spec = new LabelSpecRecord
        {
            Label = "new-label",
            Owner = "new-owner",
            Description = "new description",
            Options = "locked autoreload",
            Revision = "@5555",
            ServerId = "commit",
            ViewText = "//depot/release/..."
        };

        string updated = PerforceServiceExtensions.UpdateLabelSpecText(original, spec);

        Assert.Contains("Label: new-label", updated, StringComparison.Ordinal);
        Assert.Contains("Owner: new-owner", updated, StringComparison.Ordinal);
        Assert.Contains("Options: locked autoreload", updated, StringComparison.Ordinal);
        Assert.Contains("Revision: @5555", updated, StringComparison.Ordinal);
        Assert.Contains("ServerID: commit", updated, StringComparison.Ordinal);
        Assert.Contains("\tnew description", updated, StringComparison.Ordinal);
        Assert.Contains("\t//depot/release/...", updated, StringComparison.Ordinal);
        Assert.Contains("CustomField: preserve-me", updated, StringComparison.Ordinal);
    }

    [Fact]
    public void LabelRecord_IsLockedAndAutomatic_ComputedFromFields()
    {
        var automatic = new LabelRecord
        {
            Options = "locked noautoreload",
            Revision = "@123"
        };
        var unlocked = new LabelRecord
        {
            Options = "unlocked autoreload",
            Revision = string.Empty
        };

        Assert.True(automatic.IsLocked);
        Assert.True(automatic.IsAutomatic);
        Assert.False(unlocked.IsLocked);
        Assert.False(unlocked.IsAutomatic);
    }
}
