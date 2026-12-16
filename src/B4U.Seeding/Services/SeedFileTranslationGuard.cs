using System.IO;

namespace B4U.Seeding.Services;

internal static class SeedFileTranslationGuard
{
    public static bool ShouldReopenAsBinary(string fileType, string localPath)
    {
        if (string.IsNullOrWhiteSpace(fileType) || string.IsNullOrWhiteSpace(localPath))
        {
            return false;
        }

        if (!fileType.Contains("utf16", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return IsMalformedUtf16WithBom(localPath);
    }

    public static bool IsMalformedUtf16WithBom(string localPath)
    {
        if (!File.Exists(localPath))
        {
            return false;
        }

        FileInfo info = new(localPath);
        if (info.Length < 3 || info.Length % 2 == 0)
        {
            return false;
        }

        byte[] header = new byte[2];
        using FileStream stream = File.OpenRead(localPath);
        if (stream.Read(header, 0, header.Length) != header.Length)
        {
            return false;
        }

        bool hasUtf16Bom = (header[0] == 0xFF && header[1] == 0xFE)
            || (header[0] == 0xFE && header[1] == 0xFF);
        return hasUtf16Bom;
    }

    public static bool TryMapClientFileToLocalPath(
        string workspaceName,
        string workspaceRoot,
        string clientFile,
        out string localPath)
    {
        localPath = string.Empty;
        if (string.IsNullOrWhiteSpace(workspaceName)
            || string.IsNullOrWhiteSpace(workspaceRoot)
            || string.IsNullOrWhiteSpace(clientFile))
        {
            return false;
        }

        string clientPrefix = $"//{workspaceName.Trim('/')}/";
        if (!clientFile.StartsWith(clientPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string relativePath = clientFile[clientPrefix.Length..].Replace('/', Path.DirectorySeparatorChar);
        localPath = Path.Combine(workspaceRoot, relativePath);
        return true;
    }
}
