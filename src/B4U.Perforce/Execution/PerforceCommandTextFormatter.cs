using System.Text;
using System.Text.Json;
using B4U.Perforce.Models;

namespace B4U.Perforce.Execution;

internal sealed class PerforceCommandTextFormatter
{
    private const int TelemetryOutputPreviewChars = 24_000;
    private const int CommandPreviewMaxArgs = 24;

    public string BuildConnectionKey(PerforceConnectionSettings connection) =>
        $"{connection.Port}|{connection.User}|{connection.Client}";

    public string BuildSanitizedCommandText(string command, IReadOnlyList<string> args)
    {
        if (args.Count == 0)
        {
            return $"p4 {command}";
        }

        int includedArgs = Math.Min(args.Count, CommandPreviewMaxArgs);
        var sanitized = new string[includedArgs + (args.Count > includedArgs ? 1 : 0)];
        bool redactNext = false;
        for (int i = 0; i < includedArgs; i++)
        {
            string arg = args[i] ?? string.Empty;
            if (redactNext)
            {
                sanitized[i] = "***";
                redactNext = false;
                continue;
            }

            if (arg.Equals("-P", StringComparison.OrdinalIgnoreCase)
                || arg.Equals("--password", StringComparison.OrdinalIgnoreCase))
            {
                sanitized[i] = arg;
                redactNext = true;
                continue;
            }

            if (arg.StartsWith("-P", StringComparison.OrdinalIgnoreCase) && arg.Length > 2)
            {
                sanitized[i] = "-P***";
                continue;
            }

            sanitized[i] = arg;
        }

        if (args.Count > includedArgs)
        {
            sanitized[^1] = $"... [{args.Count - includedArgs} more args]";
        }

        return $"p4 {command} {string.Join(" ", sanitized)}";
    }

    public string BuildCliCommandPreview(PerforceCommandRequest request)
    {
        var commandParts = new List<string>
        {
            "-c",
            request.Connection.Client,
            "-p",
            request.Connection.Port,
            "-u",
            request.Connection.User
        };

        if (request.OutputMode == PerforceCommandOutputMode.TaggedJson)
        {
            commandParts.Add("-Mj");
            commandParts.Add("-ztag");
        }

        commandParts.Add(request.Command);
        int includedArgs = Math.Min(request.Args.Count, CommandPreviewMaxArgs);
        for (int i = 0; i < includedArgs; i++)
        {
            commandParts.Add(request.Args[i]);
        }

        if (request.Args.Count > includedArgs)
        {
            commandParts.Add($"... [{request.Args.Count - includedArgs} more args]");
        }

        return string.Join(' ', commandParts.Select(QuoteCliPreviewArgument));
    }

    public string SerializeJsonLines(IReadOnlyList<JsonElement> records) =>
        string.Join('\n', records.Select(elem => JsonSerializer.Serialize(elem)));

    public string ConvertRawTextRecordsToText(IReadOnlyList<JsonElement> records)
    {
        var builder = new StringBuilder();
        foreach (JsonElement elem in records)
        {
            if (elem.ValueKind != JsonValueKind.String)
            {
                continue;
            }

            string value = elem.GetString() ?? string.Empty;
            if (value.Length == 0)
            {
                continue;
            }

            builder.Append(value);
            if (!(value.EndsWith('\n') || value.EndsWith("\r\n", StringComparison.Ordinal)))
            {
                builder.Append('\n');
            }
        }

        return builder.ToString();
    }

    public string? BuildTextPreview(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        if (text.Length <= TelemetryOutputPreviewChars)
        {
            return text;
        }

        return $"{text[..TelemetryOutputPreviewChars]}\n... [truncated]";
    }

    public string BuildJsonElementsPreview(IReadOnlyList<JsonElement> elements)
    {
        if (elements.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        for (int i = 0; i < elements.Count; i++)
        {
            string serialized = JsonSerializer.Serialize(elements[i]);
            if (builder.Length + serialized.Length > TelemetryOutputPreviewChars)
            {
                builder.AppendLine("... [truncated]");
                break;
            }

            if (builder.Length > 0)
            {
                builder.AppendLine();
            }

            builder.Append(serialized);
        }

        return builder.ToString();
    }

    private static string QuoteCliPreviewArgument(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "\"\"";
        }

        return value.Any(char.IsWhiteSpace) ? $"\"{value}\"" : value;
    }
}
