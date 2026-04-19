using System.Text;
using System.Text.RegularExpressions;

namespace B4U.Perforce;

internal static class PerforceFormUtilities
{
    public static string ReadSingleField(string raw, string fieldName)
    {
        string pattern = $"^{Regex.Escape(fieldName)}:\\s*(.*)$";
        Match match = Regex.Match(raw, pattern, RegexOptions.Multiline);
        return match.Success ? match.Groups[1].Value.Trim() : string.Empty;
    }

    public static string ReadMultilineField(string raw, string fieldName)
    {
        string[] lines = NormalizeLines(raw);
        int startIndex = FindFieldIndex(lines, fieldName);
        if (startIndex < 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        for (int i = startIndex + 1; i < lines.Length; i++)
        {
            string line = lines[i];
            if (line.Length == 0)
            {
                if (builder.Length > 0)
                {
                    builder.AppendLine();
                }

                continue;
            }

            if (!line.StartsWith('\t'))
            {
                break;
            }

            if (builder.Length > 0)
            {
                builder.AppendLine();
            }

            builder.Append(line.TrimStart('\t'));
        }

        return builder.ToString();
    }

    public static string ReplaceSingleLineField(string raw, string fieldName, string value)
    {
        string[] lines = NormalizeLines(raw);
        string replacement = $"{fieldName}: {value?.Trim() ?? string.Empty}";
        int fieldIndex = FindFieldIndex(lines, fieldName);
        if (fieldIndex >= 0)
        {
            lines[fieldIndex] = replacement;
            return string.Join('\n', lines);
        }

        return $"{raw.TrimEnd('\r', '\n')}{Environment.NewLine}{replacement}{Environment.NewLine}";
    }

    public static string ReplaceMultilineField(string raw, string fieldName, string value)
    {
        string[] lines = NormalizeLines(raw);
        var output = new List<string>(lines.Length + 8);
        bool replaced = false;
        bool skippingOldBody = false;

        foreach (string line in lines)
        {
            if (!replaced && string.Equals(line.Trim(), $"{fieldName}:", StringComparison.Ordinal))
            {
                output.Add($"{fieldName}:");
                foreach (string valueLine in NormalizeMultilineValue(value))
                {
                    output.Add($"\t{valueLine}");
                }

                output.Add(string.Empty);
                replaced = true;
                skippingOldBody = true;
                continue;
            }

            if (skippingOldBody)
            {
                if (line.StartsWith('\t') || string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                skippingOldBody = false;
            }

            output.Add(line);
        }

        if (!replaced)
        {
            if (output.Count > 0 && output[^1].Length != 0)
            {
                output.Add(string.Empty);
            }

            output.Add($"{fieldName}:");
            foreach (string valueLine in NormalizeMultilineValue(value))
            {
                output.Add($"\t{valueLine}");
            }

            output.Add(string.Empty);
        }

        return string.Join('\n', output);
    }

    public static string UpdateSubmittedChangeForm(
        string raw,
        string user,
        string client,
        DateTimeOffset submittedAtUtc,
        string? description = null)
    {
        string updated = ReplaceSingleLineField(raw, "User", user);
        updated = ReplaceSingleLineField(updated, "Client", client);
        updated = ReplaceSingleLineField(updated, "Date", submittedAtUtc.ToString("yyyy/MM/dd HH:mm:ss"));

        if (!string.IsNullOrWhiteSpace(description))
        {
            updated = ReplaceMultilineField(updated, "Description", description);
        }

        return updated;
    }

    private static string[] NormalizeLines(string raw) =>
        raw.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');

    private static IEnumerable<string> NormalizeMultilineValue(string? value) =>
        (value ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');

    private static int FindFieldIndex(IReadOnlyList<string> lines, string fieldName)
    {
        string prefix = $"{fieldName}:";
        for (int i = 0; i < lines.Count; i++)
        {
            if (lines[i].StartsWith(prefix, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}
