using System.Diagnostics;
using B4U.Perforce.Models;
using B4U.Perforce.Parsing;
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
        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("opened", ["-c", changeId]).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<OpenedFileRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(OpenedAsync));
    }

    /// <summary>
    /// Gets opened records that intersect the specified depot paths.
    /// </summary>
    public static async Task<IReadOnlyList<OpenedFileRecord>> OpenedAsync(this PerforceService svc, IReadOnlyList<string> depotPaths, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(OpenedAsync));
        if (depotPaths == null || depotPaths.Count == 0)
        {
            return [];
        }

        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("opened", depotPaths.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<OpenedFileRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(OpenedAsync));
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

        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("edit", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<EditRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(EditAsync));
    }

    public static async Task<IReadOnlyList<ReopenRecord>> ReopenAsync(this PerforceService svc, string changeId, IReadOnlyList<string> paths, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(ReopenAsync));
        var results = new List<ReopenRecord>();

        if (paths == null || paths.Count == 0)
            return results;

        var args = new List<string> { "-c", changeId };
        args.AddRange(paths);

        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("reopen", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<ReopenRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(ReopenAsync));
    }

    /// <summary>
    /// Reopens files in a changelist and returns the number of per-file records reported by Perforce.
    /// </summary>
    public static async Task<int> ReopenCountAsync(
        this PerforceService svc,
        string changeId,
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(ReopenCountAsync));
        if (paths == null || paths.Count == 0)
        {
            return 0;
        }

        var args = new List<string>(paths.Count + 2) { "-c", changeId };
        args.AddRange(paths);

        int recordCount = 0;
        string? output = await svc.RunNativeWithProgressCallbackAsync(
                "reopen",
                args.ToArray(),
                progressCallback: null,
                outputCallback: _ => System.Threading.Interlocked.Increment(ref recordCount),
                collectOutput: false,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (output != null)
        {
            svc.Logger.Information(
                "ReopenCountAsync completed through native count-only path. TargetChange={ChangeId} RequestedFiles={RequestedFiles} ResultRecords={ResultRecords}",
                changeId,
                paths.Count,
                recordCount);
            return recordCount;
        }

        output = await svc.RunAsync("reopen", args.ToArray()).ConfigureAwait(false);
        IReadOnlyList<ReopenRecord> results = PerforceJsonRecordParser.ParseRecords<ReopenRecord>(
                output,
                svc.SerializerOptions,
                svc.Logger,
                nameof(ReopenCountAsync))
            .ToList();
        return results.Count;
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

        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("reopen", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<ReopenRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(ReopenAsTypeAsync));
    }

    public static async Task<IReadOnlyList<FStatRecord>> FstatAsync(this PerforceService svc, string path, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(FstatAsync));
        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("fstat", ["-Olhp", "-Dl", path]).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<FStatRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(FstatAsync));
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

        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("fstat", ["-Olhp", "-Dl", .. paths.Where(path => !string.IsNullOrWhiteSpace(path))]).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<FStatRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(FstatAsync));
    }

    /// <summary>
    /// Gets fstat info for a shelved file in a specific changelist.
    /// </summary>
    public static async Task<IReadOnlyList<FStatRecord>> FstatShelvedAsync(this PerforceService svc, string depotFile, string changeId, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(FstatShelvedAsync));
        // Use -Rs to get shelved file info, -e to specify the changelist
        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("fstat", ["-Olhp", "-Rs", "-e", changeId, depotFile]).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<FStatRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(FstatShelvedAsync));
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

        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("revert", paths.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<RevertRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(RevertAsync));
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

        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("revert", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<RevertRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(RevertUnchangedAsync));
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
        IReadOnlyList<FileLogRecord> records = await FileLogAsync(
            svc,
            path,
            new PerforceFileLogQueryOptions(maxNumRevisions),
            cancellationToken).ConfigureAwait(false);
        return records.FirstOrDefault();
    }

    /// <summary>
    /// Runs filelog with explicit query options and returns all matched file records.
    /// </summary>
    public static async Task<IReadOnlyList<FileLogRecord>> FileLogAsync(
        this PerforceService svc,
        string path,
        PerforceFileLogQueryOptions options,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(FileLogAsync));
        if (string.IsNullOrWhiteSpace(path))
        {
            return [];
        }

        int maxRevisions = Math.Clamp(options.MaxRevisions, 1, 5000);
        var args = new List<string>(6);
        if (options.IncludeLongDescriptions)
        {
            args.Add("-l");
        }

        if (options.IncludeFileTypes)
        {
            args.Add("-t");
        }

        if (options.FollowBranches)
        {
            args.Add("-i");
        }

        if (options.ContentHistory)
        {
            args.Add("-h");
        }

        args.Add($"-m{maxRevisions}");
        args.Add(path);

        IReadOnlyList<System.Text.Json.JsonElement> records = await svc.RunRecordsAsync("filelog", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<FileLogRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(FileLogAsync));
    }
}
