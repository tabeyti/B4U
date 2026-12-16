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

    public static IReadOnlyList<T> ParseRecords<T>(
        IReadOnlyList<JsonElement> records,
        JsonSerializerOptions options,
        ILogger logger,
        string operationName,
        Func<JsonElement, bool>? filter = null)
    {
        if (records.Count == 0)
        {
            return [];
        }

        var results = new List<T>(records.Count);
        foreach (JsonElement element in records)
        {
            if (!TryDeserializeRecord(element, options, logger, operationName, filter, out T? record))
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

    public static T? ParseSingle<T>(
        IReadOnlyList<JsonElement> records,
        JsonSerializerOptions options,
        ILogger logger,
        string operationName,
        Func<JsonElement, bool>? filter = null)
    {
        foreach (T record in ParseRecords<T>(records, options, logger, operationName, filter))
        {
            return record;
        }

        return default;
    }

    public static IReadOnlyList<JsonElement> ParseJsonElements(
        string? output,
        ILogger logger,
        string operationName)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        var results = new List<JsonElement>();
        foreach (string line in EnumerateNonEmptyLines(output))
        {
            if (TryParseJsonElement(line, out JsonElement element))
            {
                results.Add(element);
                continue;
            }

            logger.Warning(
                "{OperationName}: Failed to parse line as JSON. Line preview: {LinePreview}",
                operationName,
                PreviewLine(line));
        }

        return results;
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
            return TryDeserializeRecord(parsed, options, logger, operationName, filter: null, out record);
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

    private static bool TryDeserializeRecord<T>(
        JsonElement element,
        JsonSerializerOptions options,
        ILogger logger,
        string operationName,
        Func<JsonElement, bool>? filter,
        out T? record)
    {
        record = default;

        if (typeof(T) == typeof(string))
        {
            if (filter is null || filter(element))
            {
                record = (T)(object)element.GetRawText();
                return true;
            }

            return false;
        }

        if (typeof(T) != typeof(JsonElement) && element.ValueKind != JsonValueKind.Object)
        {
            logger.Debug(
                "{OperationName}: Skipping non-object {RecordType} record. JsonValueKind={JsonValueKind} Line preview: {LinePreview}",
                operationName,
                typeof(T).Name,
                element.ValueKind,
                PreviewLine(element.GetRawText()));
            return false;
        }

        if (filter is not null && !filter(element))
        {
            return false;
        }

        try
        {
            record = element.Deserialize<T>(options);
            return record is not null;
        }
        catch (Exception ex)
        {
            logger.Warning(
                ex,
                "{OperationName}: Failed to deserialize {RecordType}. Line preview: {LinePreview}",
                operationName,
                typeof(T).Name,
                PreviewLine(element.GetRawText()));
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
