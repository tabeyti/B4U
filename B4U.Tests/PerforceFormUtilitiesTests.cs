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
}
