using System.Text.Json;
using Serilog;

namespace B4U.Perforce.Parsing;

internal static class PerforceJsonRecordParser
{
    public static IReadOnlyList<T> ParseRecords<T>(
        string? output,
        JsonSerializerOptions options,
        ILogger logger,
        string operationName,
        Func<JsonElement, bool>? filter = null)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        var results = new List<T>();
        foreach (string line in EnumerateNonEmptyLines(output))
        {
            if (!TryParseRecord(line, options, logger, operationName, filter, out T? record))
            {
                continue;
            }

            if (record is not null)
            {
                results.Add(record);
            }
        }

        return results;
    }

    public static T? ParseSingle<T>(
        string? output,
        JsonSerializerOptions options,
        ILogger logger,
        string operationName,
        Func<JsonElement, bool>? filter = null)
    {
        foreach (T record in ParseRecords<T>(output, options, logger, operationName, filter))
        {
            return record;
        }

        return default;
    }

    public static IEnumerable<string> EnumerateNonEmptyLines(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            yield break;
        }

        int start = 0;
        while (start < text.Length)
        {
            int end = text.IndexOf('\n', start);
            if (end < 0)
            {
                end = text.Length;
            }

            int length = end - start;
            if (length > 0 && text[start + length - 1] == '\r')
            {
                length--;
            }

            if (length > 0)
            {
                string line = text.Substring(start, length);
                if (!string.IsNullOrWhiteSpace(line))
                {
                    yield return line;
                }
            }

            if (end == text.Length)
            {
                break;
            }

            start = end + 1;
        }
    }

    private static bool TryParseRecord<T>(
        string line,
        JsonSerializerOptions options,
        ILogger logger,
        string operationName,
        Func<JsonElement, bool>? filter,
        out T? record)
    {
        record = default;

        if (typeof(T) == typeof(string))
        {
            if (filter is null)
            {
                record = (T)(object)line;
                return true;
            }

            if (TryParseJsonElement(line, out JsonElement parsedForFilter) && filter(parsedForFilter))
            {
                record = (T)(object)line;
                return true;
            }

            return false;
        }

        if (!TryParseJsonElement(line, out JsonElement parsed))
        {
            logger.Warning(
                "{OperationName}: Failed to parse {RecordType} line as JSON. Line preview: {LinePreview}",
                operationName,
                typeof(T).Name,
                PreviewLine(line));
            return false;
        }

        if (typeof(T) != typeof(JsonElement) && parsed.ValueKind != JsonValueKind.Object)
        {
            logger.Debug(
                "{OperationName}: Skipping non-object {RecordType} record. JsonValueKind={JsonValueKind} Line preview: {LinePreview}",
                operationName,
                typeof(T).Name,
                parsed.ValueKind,
                PreviewLine(line));
            return false;
        }

        if (filter is not null && !filter(parsed))
        {
            return false;
        }

        try
        {
            record = JsonSerializer.Deserialize<T>(parsed.GetRawText(), options);
            return record is not null;
        }
        catch (Exception ex)
        {
            logger.Warning(
                ex,
                "{OperationName}: Failed to deserialize {RecordType}. Line preview: {LinePreview}",
                operationName,
                typeof(T).Name,
                PreviewLine(line));
            return false;
        }
    }

    private static bool TryParseJsonElement(string line, out JsonElement element)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(line);
            element = doc.RootElement.Clone();
            return true;
        }
        catch
        {
            element = default;
            return false;
        }
    }

    private static string PreviewLine(string line)
    {
        const int maxChars = 300;
        if (line.Length <= maxChars)
        {
            return line;
        }

        return $"{line[..maxChars]}... [truncated]";
    }
}
