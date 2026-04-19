using System.Diagnostics;
using System.Text.Json;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// File operation Perforce service extensions (edit, revert, reopen, opened, fstat, print).
/// </summary>
public static partial class PerforceServiceExtensions
{
    public static async Task<IReadOnlyList<OpenedFileRecord>> OpenedAsync(this PerforceService svc, string changeId, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(OpenedAsync));
        var results = new List<OpenedFileRecord>();

        string? output = await svc.RunAsync("opened", ["-c", changeId]).ConfigureAwait(false);
        if (null == output) return [];
        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var cr = JsonSerializer.Deserialize<OpenedFileRecord>(line, svc.SerializerOptions);
                if (null == cr) continue;
                results.Add(cr);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing opened file records");
            return [];
        }
        return results;
    }

    /// <summary>
    /// Opens one or more files for edit (checkout).
    /// </summary>
    public static async Task<IReadOnlyList<EditRecord>> EditAsync(
        this PerforceService svc,
        IReadOnlyList<string> paths,
        string? changeId = null,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(EditAsync));
        var results = new List<EditRecord>();

        if (paths == null || paths.Count == 0)
        {
            return results;
        }

        var args = new List<string>();
        if (!string.IsNullOrWhiteSpace(changeId))
        {
            args.Add("-c");
            args.Add(changeId);
        }

        args.AddRange(paths);

        string? output = await svc.RunAsync("edit", args.ToArray()).ConfigureAwait(false);
        if (output is null)
        {
            return results;
        }

        try
        {
            foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                EditRecord? record = JsonSerializer.Deserialize<EditRecord>(line, svc.SerializerOptions);
                if (record is null)
                {
                    continue;
                }

                results.Add(record);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing edit records");
            return [];
        }

        return results;
    }

    public static async Task<IReadOnlyList<ReopenRecord>> ReopenAsync(this PerforceService svc, string changeId, IReadOnlyList<string> paths, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(ReopenAsync));
        var results = new List<ReopenRecord>();

        if (paths == null || paths.Count == 0)
            return results;

        var args = new List<string> { "-c", changeId };
        args.AddRange(paths);

        string? output = await svc.RunAsync("reopen", args.ToArray()).ConfigureAwait(false);
        if (output is null) return results;

        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var rec = JsonSerializer.Deserialize<ReopenRecord>(line, svc.SerializerOptions);
                if (rec is null) continue;
                results.Add(rec);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing reopen records");
            return [];
        }

        return results;
    }

    /// <summary>
    /// Reopens files in a changelist with an explicit Perforce file type.
    /// </summary>
    public static async Task<IReadOnlyList<ReopenRecord>> ReopenAsTypeAsync(
        this PerforceService svc,
        string changeId,
        string fileType,
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(ReopenAsTypeAsync));
        var results = new List<ReopenRecord>();

        if (paths == null || paths.Count == 0 || string.IsNullOrWhiteSpace(fileType))
        {
            return results;
        }

        var args = new List<string> { "-c", changeId, "-t", fileType };
        args.AddRange(paths);

        string? output = await svc.RunAsync("reopen", args.ToArray()).ConfigureAwait(false);
        if (output is null)
        {
            return results;
        }

        try
        {
            foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                ReopenRecord? rec = JsonSerializer.Deserialize<ReopenRecord>(line, svc.SerializerOptions);
                if (rec is null)
                {
                    continue;
                }

                results.Add(rec);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing reopen records for type change");
            return [];
        }

        return results;
    }

    public static async Task<IReadOnlyList<FStatRecord>> FstatAsync(this PerforceService svc, string path, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(FstatAsync));
        var results = new List<FStatRecord>();

        string? output = await svc.RunAsync("fstat", ["-Olhp", "-Dl", path]).ConfigureAwait(false);
        if (null == output) return [];

        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var cr = JsonSerializer.Deserialize<FStatRecord>(line, svc.SerializerOptions);
                if (null == cr) continue;
                results.Add(cr);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing change records");
            return [];
        }
        return results;
    }

    /// <summary>
    /// Gets fstat info for multiple depot or local paths in a single command.
    /// </summary>
    public static async Task<IReadOnlyList<FStatRecord>> FstatAsync(this PerforceService svc, IReadOnlyList<string> paths, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(FstatAsync));
        var results = new List<FStatRecord>();

        if (paths == null || paths.Count == 0)
        {
            return results;
        }

        string? output = await svc.RunAsync("fstat", ["-Olhp", "-Dl", .. paths.Where(path => !string.IsNullOrWhiteSpace(path))]).ConfigureAwait(false);
        if (output is null)
        {
            return [];
        }

        try
        {
            foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                FStatRecord? record = JsonSerializer.Deserialize<FStatRecord>(line, svc.SerializerOptions);
                if (record is null)
                {
                    continue;
                }

                results.Add(record);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing fstat records");
            return [];
        }

        return results;
    }

    /// <summary>
    /// Gets fstat info for a shelved file in a specific changelist.
    /// </summary>
    public static async Task<IReadOnlyList<FStatRecord>> FstatShelvedAsync(this PerforceService svc, string depotFile, string changeId, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(FstatShelvedAsync));
        var results = new List<FStatRecord>();

        // Use -Rs to get shelved file info, -e to specify the changelist
        string? output = await svc.RunAsync("fstat", ["-Olhp", "-Rs", "-e", changeId, depotFile]).ConfigureAwait(false);
        if (null == output) return [];

        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var cr = JsonSerializer.Deserialize<FStatRecord>(line, svc.SerializerOptions);
                if (null == cr) continue;
                results.Add(cr);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing shelved fstat records");
            return [];
        }
        return results;
    }

    /// <summary>
    /// Prints file content to a string (for small files like diffs).
    /// Uses RunRawAsync to get raw file content instead of JSON-formatted output.
    /// </summary>
    public static async Task<string?> PrintToStringAsync(this PerforceService svc, string fileSpec, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(PrintToStringAsync));
        
        // Use -q to suppress the file header, and RunRawAsync to get raw content (not JSON)
        string? output = await svc.RunRawAsync("print", "-q", fileSpec).ConfigureAwait(false);
        return output;
    }

    /// <summary>
    /// Revert one or more files in the default changelist.
    /// </summary>
    public static async Task<IReadOnlyList<RevertRecord>> RevertAsync(this PerforceService svc, IReadOnlyList<string> paths, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(RevertAsync));
        var results = new List<RevertRecord>();

        if (paths.Count == 0) return results;

        string? output = await svc.RunAsync("revert", paths.ToArray()).ConfigureAwait(false);
        if (null == output) return results;

        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var record = JsonSerializer.Deserialize<RevertRecord>(line, svc.SerializerOptions);
                if (record != null)
                    results.Add(record);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to parse revert output");
        }

        return results;
    }

    /// <summary>
    /// Revert only unchanged files among the provided paths (p4 revert -a ...).
    /// </summary>
    public static async Task<IReadOnlyList<RevertRecord>> RevertUnchangedAsync(this PerforceService svc, IReadOnlyList<string> paths, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(RevertUnchangedAsync));
        var results = new List<RevertRecord>();

        if (paths.Count == 0) return results;

        var args = new List<string> { "-a" };
        args.AddRange(paths);

        string? output = await svc.RunAsync("revert", args.ToArray()).ConfigureAwait(false);
        if (null == output) return results;

        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var record = JsonSerializer.Deserialize<RevertRecord>(line, svc.SerializerOptions);
                if (record != null)
                    results.Add(record);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to parse revert -a output");
        }

        return results;
    }

    public static async Task<string> PrintAsync(this PerforceService svc, string path, CancellationToken cancellationToken = default)
    {
        var cmd = $"print {path}";
        svc.Logger.Information("Running command: p4 {Args}", cmd);
        try
        {
            return await svc.RunRawAsync("print", [path]).ConfigureAwait(false) ?? string.Empty;
        }
        catch (Exception ex)
        {
            svc.Logger.Error("RunAsync threw an exception", ex);
            return string.Empty;
        }
    }

    public static async Task PrintAsync(this PerforceService svc,
        string depotPathAndRev,
        string outputPath,
        IProgress<(long bytesTransferred, long totalBytes)>? progress = null,
        long totalBytes = 0,
        CancellationToken cancellationToken = default)
    {
        totalBytes = totalBytes != 0 ? totalBytes : (await svc.FstatAsync(depotPathAndRev)).First()!.FileSize;
        if (totalBytes <= 0)
        {
            throw new InvalidOperationException("Failed to determine file size.");
        }

        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "p4",
                Arguments = $"print -q {depotPathAndRev}",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };

        process.Start();

        const int bufferSize = 81920; // 80 KB
        long bytesReadTotal = 0;

        await using var output = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await using var reader = process.StandardOutput.BaseStream;

        byte[] buffer = new byte[bufferSize];
        int bytesRead;

        while ((bytesRead = await reader.ReadAsync(buffer, 0, buffer.Length, cancellationToken)) > 0)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                process.Kill();
                return;
            }
            await output.WriteAsync(buffer, 0, bytesRead, cancellationToken);
            bytesReadTotal += bytesRead;

            progress?.Report((bytesReadTotal, totalBytes));
        }

        await process.WaitForExitAsync(cancellationToken);
    }

    public static async Task<FileLogRecord?> FileLogAsync(this PerforceService svc, string path, int maxNumRevisions, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(FileLogAsync));

        List<FileLogRecord> results = new();
        string? output = await svc.RunAsync("filelog", [$"-m{maxNumRevisions}", $"{path}"]).ConfigureAwait(false);
        if (null == output) return null;
        try
        {
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var cr = JsonSerializer.Deserialize<FileLogRecord>(line, svc.SerializerOptions);
                if (null == cr) continue;
                results.Add(cr);
            }
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Error deserializing file log records");
            return null;
        }
        return results.FirstOrDefault();
    }
}
