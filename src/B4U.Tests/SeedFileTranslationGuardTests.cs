using B4U.Seeding.Services;

namespace B4U.Tests;

public sealed class SeedFileTranslationGuardTests
{
    [Fact]
    public void IsMalformedUtf16WithBom_ReturnsTrue_ForOddLengthUtf16Payload()
    {
        string filePath = Path.Combine(Path.GetTempPath(), $"b4u-utf16-odd-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(filePath, [0xFF, 0xFE, 0x41, 0x00, 0x00]);
            Assert.True(SeedFileTranslationGuard.IsMalformedUtf16WithBom(filePath));
        }
        finally
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
    }

    [Fact]
    public void IsMalformedUtf16WithBom_ReturnsFalse_ForEvenLengthUtf16Payload()
    {
        string filePath = Path.Combine(Path.GetTempPath(), $"b4u-utf16-even-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(filePath, [0xFF, 0xFE, 0x41, 0x00]);
            Assert.False(SeedFileTranslationGuard.IsMalformedUtf16WithBom(filePath));
        }
        finally
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
    }

    [Fact]
    public void ShouldReopenAsBinary_ReturnsFalse_ForNonUtf16FileType()
    {
        string filePath = Path.Combine(Path.GetTempPath(), $"b4u-text-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(filePath, [0xFF, 0xFE, 0x41, 0x00, 0x00]);
            Assert.False(SeedFileTranslationGuard.ShouldReopenAsBinary("text", filePath));
        }
        finally
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
    }

    [Fact]
    public void TryMapClientFileToLocalPath_MapsWorkspaceClientSyntax()
    {
        bool mapped = SeedFileTranslationGuard.TryMapClientFileToLocalPath(
            "ws-test",
            @"C:\seed\workspace",
            "//ws-test/Engine/Source/a.rc",
            out string localPath);

        Assert.True(mapped);
        Assert.Equal(Path.Combine(@"C:\seed\workspace", "Engine", "Source", "a.rc"), localPath);
    }
}
