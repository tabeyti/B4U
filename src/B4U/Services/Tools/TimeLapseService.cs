using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using B4U.Models.TimeLapse;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;

namespace B4U.Services.Tools;

/// <inheritdoc />
public sealed class TimeLapseService : ITimeLapseService
{
    private readonly PerforceService _perforceService;

    public TimeLapseService(PerforceService perforceService)
    {
        _perforceService = perforceService;
    }

    /// <inheritdoc />
    public async Task<TimeLapseIndex> LoadIndexAsync(
        string depotFile,
        int maxRevisions,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(depotFile))
        {
            return new TimeLapseIndex(string.Empty, [], [], new Dictionary<string, TimeLapseRevisionMetadata>());
        }

        int normalizedMax = Math.Clamp(maxRevisions, 1, 5000);
        using IDisposable commandGroup = _perforceService.BeginCommandGroup("Load Time Lapse");
        Task<IReadOnlyList<FileLogRecord>> fileLogTask = _perforceService.FileLogAsync(
            depotFile,
            new PerforceFileLogQueryOptions(normalizedMax, IncludeLongDescriptions: true, IncludeFileTypes: true),
            cancellationToken);
        Task<IReadOnlyList<AnnotateLineRecord>> annotateTask = _perforceService.TimeLapseAnnotateAsync(
            depotFile,
            cancellationToken);

        await Task.WhenAll(fileLogTask, annotateTask).ConfigureAwait(false);

        IReadOnlyList<FileLogRecord> fileLogs = await fileLogTask.ConfigureAwait(false);
        IReadOnlyList<AnnotateLineRecord> annotateRecords = await annotateTask.ConfigureAwait(false);
        FileLogRecord? fileLog = fileLogs.FirstOrDefault();
        if (fileLog == null)
        {
            IReadOnlyDictionary<string, TimeLapseRevisionMetadata> metadataOnly = BuildMetadataFromAnnotate(annotateRecords);
            return new TimeLapseIndex(
                depotFile,
                [],
                BuildLines(annotateRecords, metadataOnly),
                metadataOnly);
        }

        int count = Math.Min(
            fileLog.Revisions.Count,
            Math.Min(fileLog.Changes.Count,
                Math.Min(fileLog.Times.Count,
                    Math.Min(fileLog.Users.Count,
                        Math.Min(fileLog.Actions.Count, fileLog.Descriptions.Count)))));
        List<TimeLapseRevision> revisions = new(count);
        for (int i = 0; i < count; i++)
        {
            int revisionNumber = SafeToInt(fileLog.Revisions[i]);
            long change = fileLog.Changes[i];
            string fileType = i < fileLog.FileTypes.Count ? fileLog.FileTypes[i] : string.Empty;
            revisions.Add(new TimeLapseRevision(
                fileLog.DepotFile,
                revisionNumber,
                change,
                fileLog.Users[i],
                string.Empty,
                fileLog.Actions[i],
                fileType,
                0,
                fileLog.Times[i] > 0 ? DateTimeOffset.FromUnixTimeSeconds(fileLog.Times[i]).LocalDateTime : null,
                fileLog.Descriptions[i]));
        }

        revisions.Sort(static (left, right) => left.Revision.CompareTo(right.Revision));
        IReadOnlyDictionary<string, TimeLapseRevisionMetadata> metadata = BuildMetadata(fileLog, count, annotateRecords);
        return new TimeLapseIndex(
            fileLog.DepotFile,
            revisions,
            BuildLines(annotateRecords, metadata),
            metadata);
    }

    private static IReadOnlyList<TimeLapseLine> BuildLines(
        IReadOnlyList<AnnotateLineRecord> annotateRecords,
        IReadOnlyDictionary<string, TimeLapseRevisionMetadata> metadata)
    {
        DateTimeOffset? oldest = null;
        DateTimeOffset? newest = null;
        foreach (TimeLapseRevisionMetadata item in metadata.Values)
        {
            if (!item.SubmittedAt.HasValue)
            {
                continue;
            }

            oldest = !oldest.HasValue || item.SubmittedAt < oldest ? item.SubmittedAt : oldest;
            newest = !newest.HasValue || item.SubmittedAt > newest ? item.SubmittedAt : newest;
        }

        var lines = new List<TimeLapseLine>(annotateRecords.Count);
        for (int i = 0; i < annotateRecords.Count; i++)
        {
            AnnotateLineRecord record = annotateRecords[i];
            metadata.TryGetValue(record.Change, out TimeLapseRevisionMetadata? lineMetadata);
            DateTimeOffset? submittedAt = lineMetadata?.SubmittedAt
                ?? (record.Time > 0 ? DateTimeOffset.FromUnixTimeSeconds(record.Time).LocalDateTime : null);
            lines.Add(new TimeLapseLine(
                record.LineNumber > 0 ? record.LineNumber : i + 1,
                record.Change,
                record.Lower,
                record.Upper,
                !string.IsNullOrWhiteSpace(lineMetadata?.User) ? lineMetadata.User : record.User,
                submittedAt,
                record.Data,
                record.IsDeleted,
                CalculateAgeRatio(submittedAt, oldest, newest)));
        }

        return lines;
    }

    internal static IReadOnlyDictionary<string, TimeLapseRevisionMetadata> BuildMetadata(
        FileLogRecord fileLog,
        int revisionCount,
        IReadOnlyList<AnnotateLineRecord> annotateRecords)
    {
        Dictionary<string, TimeLapseRevisionMetadata> metadata = new(StringComparer.Ordinal);
        int count = Math.Min(
            revisionCount,
            Math.Min(fileLog.Changes.Count,
                Math.Min(fileLog.Times.Count,
                    Math.Min(fileLog.Users.Count, fileLog.Descriptions.Count))));

        for (int i = 0; i < count; i++)
        {
            string change = fileLog.Changes[i].ToString();
            if (string.IsNullOrWhiteSpace(change))
            {
                continue;
            }

            metadata[change] = new TimeLapseRevisionMetadata(
                change,
                fileLog.Users[i],
                string.Empty,
                fileLog.Times[i] > 0 ? DateTimeOffset.FromUnixTimeSeconds(fileLog.Times[i]).LocalDateTime : null,
                fileLog.Descriptions[i]);
        }

        AddAnnotateFallbackMetadata(metadata, annotateRecords);
        return metadata;
    }

    private static IReadOnlyDictionary<string, TimeLapseRevisionMetadata> BuildMetadataFromAnnotate(
        IReadOnlyList<AnnotateLineRecord> annotateRecords)
    {
        Dictionary<string, TimeLapseRevisionMetadata> metadata = new(StringComparer.Ordinal);
        AddAnnotateFallbackMetadata(metadata, annotateRecords);
        return metadata;
    }

    private static void AddAnnotateFallbackMetadata(
        Dictionary<string, TimeLapseRevisionMetadata> metadata,
        IReadOnlyList<AnnotateLineRecord> annotateRecords)
    {
        foreach (AnnotateLineRecord record in annotateRecords)
        {
            if (string.IsNullOrWhiteSpace(record.Change) || metadata.ContainsKey(record.Change))
            {
                continue;
            }

            metadata[record.Change] = new TimeLapseRevisionMetadata(
                record.Change,
                record.User,
                string.Empty,
                record.Time > 0 ? DateTimeOffset.FromUnixTimeSeconds(record.Time).LocalDateTime : null,
                string.Empty);
        }
    }

    private static double CalculateAgeRatio(DateTimeOffset? submittedAt, DateTimeOffset? oldest, DateTimeOffset? newest)
    {
        if (!submittedAt.HasValue || !oldest.HasValue || !newest.HasValue || newest <= oldest)
        {
            return 1d;
        }

        double totalSeconds = (newest.Value - oldest.Value).TotalSeconds;
        if (totalSeconds <= 0)
        {
            return 1d;
        }

        return Math.Clamp((submittedAt.Value - oldest.Value).TotalSeconds / totalSeconds, 0d, 1d);
    }

    private static int SafeToInt(long value)
    {
        if (value > int.MaxValue)
        {
            return int.MaxValue;
        }

        if (value < int.MinValue)
        {
            return int.MinValue;
        }

        return (int)value;
    }
}
