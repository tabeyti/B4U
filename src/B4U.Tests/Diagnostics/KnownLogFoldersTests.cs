using B4U.Diagnostics.Core.Services;

namespace B4U.Tests.Diagnostics;

public sealed class KnownLogFoldersTests
{
    [Fact]
    public void FindLatestLogFile_ReturnsNewestTxtOrLogFile()
    {
        string folder = Path.Combine(Path.GetTempPath(), "b4u-diagnostics-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string older = Path.Combine(folder, "log20260629.txt");
            string newer = Path.Combine(folder, "log20260630.log");
            File.WriteAllText(older, "older");
            File.WriteAllText(newer, "newer");
            File.SetLastWriteTimeUtc(older, new DateTime(2026, 6, 29, 1, 0, 0, DateTimeKind.Utc));
            File.SetLastWriteTimeUtc(newer, new DateTime(2026, 6, 30, 1, 0, 0, DateTimeKind.Utc));

            string? result = KnownLogFolders.FindLatestLogFile(folder);

            Assert.Equal(newer, result);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
