using B4U.Perforce;

namespace B4U.Tests;

public sealed class PerforceFormUtilitiesTests
{
    [Fact]
    public void UpdateSubmittedChangeForm_RewritesUserClientDateAndDescription()
    {
        const string original = """
Change: 12345

Client: old-client
User: old-user
Status: submitted
Date: 2026/01/01 00:00:00
Description:
	old description
Files:
	//depot/main/file.txt#1 add
""";

        DateTimeOffset submittedAt = new DateTimeOffset(2026, 04, 01, 12, 30, 00, TimeSpan.Zero);
        string updated = PerforceFormUtilities.UpdateSubmittedChangeForm(
            original,
            "new-user",
            "new-client",
            submittedAt,
            "new description");

        Assert.Contains("Client: new-client", updated, StringComparison.Ordinal);
        Assert.Contains("User: new-user", updated, StringComparison.Ordinal);
        Assert.Contains("Date: 2026/04/01 12:30:00", updated, StringComparison.Ordinal);
        Assert.Contains("\tnew description", updated, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadMultilineField_StopsAtNextSectionBoundary()
    {
        const string raw = """
Change: 7
Description:
	first line
	second line

Files:
	//depot/main/file.txt#1 add
""";

        string description = PerforceFormUtilities.ReadMultilineField(raw, "Description");
        Assert.Equal(
            "first line\nsecond line",
            description.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n'));
    }

    [Fact]
    public void ReadFields_HandleWindowsLineEndingsAndMissingFields()
    {
        const string raw = "Client: ws-main\r\nDescription:\r\n\tline one\r\n\tline two\r\n\r\nFiles:\r\n";

        string client = PerforceFormUtilities.ReadSingleField(raw, "Client");
        string description = PerforceFormUtilities.ReadMultilineField(raw, "Description");
        string missing = PerforceFormUtilities.ReadSingleField(raw, "Owner");

        Assert.Equal("ws-main", client);
        Assert.Equal(
            "line one\nline two",
            description.Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd('\n'));
        Assert.Equal(string.Empty, missing);
    }

    [Fact]
    public void ReplaceSingleLineField_ReplacesFirstRepeatedField()
    {
        const string raw = """
Owner: first
Owner: second
Description:
	value
""";

        string updated = PerforceFormUtilities.ReplaceSingleLineField(raw, "Owner", "primary");

        Assert.Contains("Owner: primary", updated, StringComparison.Ordinal);
        Assert.Contains("Owner: second", updated, StringComparison.Ordinal);
    }

    [Fact]
    public void ReplaceMultilineField_RewritesBodyAndKeepsFollowingSection()
    {
        const string raw = """
Description:
	old line

Files:
	//depot/main/a.txt#1 add
""";

        string updated = PerforceFormUtilities.ReplaceMultilineField(raw, "Description", "new line");

        Assert.Contains("Description:", updated, StringComparison.Ordinal);
        Assert.Contains("\tnew line", updated, StringComparison.Ordinal);
        Assert.Contains("Files:", updated, StringComparison.Ordinal);
        Assert.DoesNotContain("\told line", updated, StringComparison.Ordinal);
    }

    [Fact]
    public void RemoveField_RemovesIndentedBodyAndKeepsFollowingSection()
    {
        const string raw = """
Change: 12345
Description:
	old line

Files:
	//depot/main/a.txt#1 add
	//depot/main/b.txt#2 edit

Jobs:
	job000001 fixed
""";

        string updated = PerforceFormUtilities.RemoveField(raw, "Files");

        Assert.Contains("Change: 12345", updated, StringComparison.Ordinal);
        Assert.Contains("Description:", updated, StringComparison.Ordinal);
        Assert.DoesNotContain("Files:", updated, StringComparison.Ordinal);
        Assert.DoesNotContain("//depot/main/a.txt", updated, StringComparison.Ordinal);
        Assert.Contains("Jobs:", updated, StringComparison.Ordinal);
        Assert.Contains("\tjob000001 fixed", updated, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildPendingChangeForm_IncludesExpectedSections()
    {
        string spec = PerforceFormUtilities.BuildPendingChangeForm("alice", "alice_ws", "description text");

        Assert.Contains("Change: new", spec, StringComparison.Ordinal);
        Assert.Contains("Client: alice_ws", spec, StringComparison.Ordinal);
        Assert.Contains("User: alice", spec, StringComparison.Ordinal);
        Assert.Contains("Description:", spec, StringComparison.Ordinal);
        Assert.Contains("\tdescription text", spec, StringComparison.Ordinal);
        Assert.Contains("Files:", spec, StringComparison.Ordinal);
    }
}
