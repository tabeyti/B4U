using System.Text.Json;
using System.Globalization;
using B4U.Perforce.Models;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Perforce annotate service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    /// <summary>
    /// Runs the annotate shape used by the Time-lapse tool and returns raw line records.
    /// </summary>
    public static async Task<IReadOnlyList<AnnotateLineRecord>> TimeLapseAnnotateAsync(
        this PerforceService svc,
        string fileSpec,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(TimeLapseAnnotateAsync));

        if (string.IsNullOrWhiteSpace(fileSpec))
        {
            return [];
        }

        string? output = await svc.RunAsync("annotate", ["-a", "-q", "-t", "-c", "-dl", fileSpec]).ConfigureAwait(false);
        return ParseAnnotateRecords(output ?? string.Empty, svc.SerializerOptions);
    }

    /// <summary>
    /// Runs p4 annotate and returns normalized blame lines for one file or revision spec.
    /// </summary>
    public static async Task<BlameFile> AnnotateAsync(
        this PerforceService svc,
        BlameRequest request,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(AnnotateAsync));

        if (request == null || string.IsNullOrWhiteSpace(request.FileSpec))
        {
            return new BlameFile();
        }

        List<string> args = ["-q", "-c", "-u"];
        if (request.ShowDeletedLines)
        {
            args.Add("-a");
        }

        string? traceArg = request.TraceMode switch
        {
            BlameTraceMode.Branches => "-i",
            BlameTraceMode.Integrations => "-I",
            _ => null
        };
        if (traceArg != null)
        {
            args.Add(traceArg);
        }

        string? whitespaceArg = request.WhitespaceMode switch
        {
            BlameWhitespaceMode.IgnoreLineEndings => "-dl",
            BlameWhitespaceMode.IgnoreWhitespaceChanges => "-db",
            BlameWhitespaceMode.IgnoreAllWhitespace => "-dw",
            _ => null
        };
        if (whitespaceArg != null)
        {
            args.Add(whitespaceArg);
        }

        args.Add(request.FileSpec);

        string? output = await svc.RunAsync("annotate", args.ToArray()).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output))
        {
            return new BlameFile
            {
                FileSpec = request.FileSpec,
                DepotFile = request.FileSpec,
                Extension = PerforceDiffParser.GetDepotExtension(request.FileSpec)
            };
        }

        IReadOnlyList<AnnotateLineRecord> records = ParseAnnotateRecords(output, svc.SerializerOptions);
        return BuildBlameFile(request.FileSpec, records);
    }

    internal static IReadOnlyList<AnnotateLineRecord> ParseAnnotateRecords(
        string output,
        JsonSerializerOptions serializerOptions)
    {
        var records = new List<AnnotateLineRecord>();
        if (string.IsNullOrWhiteSpace(output))
        {
            return records;
        }

        int nextLineNumber = 1;
        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(line);
                JsonElement root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (!HasProperty(root, "data", "Data"))
                {
                    continue;
                }

                string data = NormalizeAnnotateData(GetString(root, "data", "Data"));
                string change = GetString(root, "change", "Change", "lower", "Lower", "upper", "Upper");
                int lineNumber = GetInt(root, nextLineNumber, "line", "Line", "lineNo", "LineNo");
                long time = GetTimeSeconds(root, "time", "Time");

                records.Add(new AnnotateLineRecord
                {
                    DepotFile = GetString(root, "depotFile", "DepotFile"),
                    LineNumber = lineNumber,
                    Lower = GetInt(root, 0, "lower", "Lower"),
                    Upper = GetInt(root, 0, "upper", "Upper"),
                    Change = change,
                    User = GetString(root, "user", "User"),
                    Time = time,
                    Data = data,
                    IsDeleted = GetBool(root, "deleted", "IsDeleted")
                });
                nextLineNumber = lineNumber + 1;
            }
            catch (JsonException)
            {
                continue;
            }
        }

        return records;
    }

    private static BlameFile BuildBlameFile(string fileSpec, IReadOnlyList<AnnotateLineRecord> records)
    {
        var lines = new List<BlameLine>(records.Count);
        var textBuilder = new System.Text.StringBuilder();
        string depotFile = fileSpec;

        for (int i = 0; i < records.Count; i++)
        {
            AnnotateLineRecord record = records[i];
            if (!string.IsNullOrWhiteSpace(record.DepotFile))
            {
                depotFile = record.DepotFile;
            }

            if (i > 0)
            {
                textBuilder.Append('\n');
            }

            textBuilder.Append(record.Data);
            lines.Add(new BlameLine
            {
                LineNumber = record.LineNumber > 0 ? record.LineNumber : i + 1,
                Change = record.Change,
                User = record.User,
                SubmittedAt = record.Time > 0 ? DateTimeOffset.FromUnixTimeSeconds(record.Time).LocalDateTime : null,
                Text = record.Data,
                IsDeleted = record.IsDeleted
            });
        }

        return new BlameFile
        {
            FileSpec = fileSpec,
            DepotFile = depotFile,
            Extension = PerforceDiffParser.GetDepotExtension(depotFile),
            Text = textBuilder.ToString(),
            Lines = lines
        };
    }

    private static string NormalizeAnnotateData(string data)
    {
        if (string.IsNullOrEmpty(data))
        {
            return string.Empty;
        }

        return data.TrimEnd('\r', '\n');
    }

    private static string GetString(JsonElement element, params string[] propertyNames)
    {
        foreach (string propertyName in propertyNames)
        {
            if (!element.TryGetProperty(propertyName, out JsonElement property))
            {
                continue;
            }

            return property.ValueKind switch
            {
                JsonValueKind.String => property.GetString() ?? string.Empty,
                JsonValueKind.Number => property.ToString(),
                _ => string.Empty
            };
        }

        return string.Empty;
    }

    private static bool HasProperty(JsonElement element, params string[] propertyNames)
    {
        foreach (string propertyName in propertyNames)
        {
            if (element.TryGetProperty(propertyName, out _))
            {
                return true;
            }
        }

        return false;
    }

    private static int GetInt(JsonElement element, int defaultValue, params string[] propertyNames)
    {
        string value = GetString(element, propertyNames);
        return int.TryParse(value, out int parsed) ? parsed : defaultValue;
    }

    private static long GetLong(JsonElement element, long defaultValue, params string[] propertyNames)
    {
        string value = GetString(element, propertyNames);
        return long.TryParse(value, out long parsed) ? parsed : defaultValue;
    }

    private static long GetTimeSeconds(JsonElement element, params string[] propertyNames)
    {
        string value = GetString(element, propertyNames);
        if (long.TryParse(value, out long parsed))
        {
            return parsed;
        }

        if (DateTime.TryParseExact(
            value,
            "yyyy/MM/dd HH:mm:ss",
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeLocal,
            out DateTime parsedDate))
        {
            return new DateTimeOffset(parsedDate).ToUnixTimeSeconds();
        }

        return 0;
    }

    private static bool GetBool(JsonElement element, params string[] propertyNames)
    {
        foreach (string propertyName in propertyNames)
        {
            if (!element.TryGetProperty(propertyName, out JsonElement property))
            {
                continue;
            }

            return property.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.String => bool.TryParse(property.GetString(), out bool parsed) && parsed,
                JsonValueKind.Number => property.TryGetInt32(out int value) && value != 0,
                _ => false
            };
        }

        return false;
    }
}
