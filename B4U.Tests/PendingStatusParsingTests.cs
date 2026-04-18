using B4UExtensions = B4U.Extensions.PerforceServiceExtensions;

namespace B4U.Tests;

public sealed class PendingStatusParsingTests
{
    [Fact]
    public void ParseUnresolvedChangeIdsFromOutput_FiltersToTargetChanges()
    {
        string output = """
{"change":"12345","depotFile":"//depot/main/a.txt","unresolved":"1"}
{"change":"99999","depotFile":"//depot/main/z.txt","unresolved":"1"}
""";

        HashSet<string> target = new(StringComparer.OrdinalIgnoreCase) { "12345", "23456" };

        HashSet<string> parsed = B4UExtensions.ParseUnresolvedChangeIdsFromOutput(output, target);

        Assert.Contains("12345", parsed);
        Assert.DoesNotContain("99999", parsed);
    }
}
