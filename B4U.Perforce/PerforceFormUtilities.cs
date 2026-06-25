using System.Text;

namespace B4U.Perforce;

internal static class PerforceFormUtilities
{
    /// <summary>
    /// Parses raw Perforce spec text into a mutable form document.
    /// </summary>
    public static PerforceFormDocument Parse(string raw) => PerforceFormDocument.Parse(raw);

    /// <summary>
    /// Reads a single-line field value from a Perforce form.
    /// </summary>
    public static string ReadSingleField(string raw, string fieldName)
    {
        PerforceFormDocument doc = Parse(raw);
        return doc.GetSingleLine(fieldName);
    }

    /// <summary>
    /// Reads a multiline section body from a Perforce form.
    /// </summary>
    public static string ReadMultilineField(string raw, string fieldName)
    {
        PerforceFormDocument doc = Parse(raw);
        return doc.GetMultiline(fieldName);
    }

    /// <summary>
    /// Replaces or appends a single-line field in a Perforce form.
    /// </summary>
    public static string ReplaceSingleLineField(string raw, string fieldName, string value)
    {
        PerforceFormDocument doc = Parse(raw);
        doc.SetSingleLine(fieldName, value);
        return doc.ToText();
    }

    /// <summary>
    /// Replaces or appends a multiline field in a Perforce form.
    /// </summary>
    public static string ReplaceMultilineField(string raw, string fieldName, string value)
    {
        PerforceFormDocument doc = Parse(raw);
        doc.SetMultiline(fieldName, value);
        return doc.ToText();
    }

    /// <summary>
    /// Removes a field and its multiline body from a Perforce form when present.
    /// </summary>
    public static string RemoveField(string raw, string fieldName)
    {
        PerforceFormDocument doc = Parse(raw);
        doc.RemoveField(fieldName);
        return doc.ToText();
    }

    /// <summary>
    /// Rewrites submitted change metadata fields in a change spec text payload.
    /// </summary>
    public static string UpdateSubmittedChangeForm(
        string raw,
        string user,
        string client,
        DateTimeOffset submittedAtUtc,
        string? description = null)
    {
        PerforceFormDocument doc = Parse(raw);
        doc.SetSingleLine("User", user);
        doc.SetSingleLine("Client", client);
        doc.SetSingleLine("Date", submittedAtUtc.ToString("yyyy/MM/dd HH:mm:ss"));

        if (!string.IsNullOrWhiteSpace(description))
        {
            doc.SetMultiline("Description", description);
        }

        return doc.ToText();
    }

    /// <summary>
    /// Builds a new pending changelist form payload.
    /// </summary>
    public static string BuildPendingChangeForm(string user, string client, string description)
    {
        PerforceFormDocument doc = Parse("Change: new\nStatus: new\nDescription:\n\t\n\nFiles:\n");
        doc.SetSingleLine("Client", client);
        doc.SetSingleLine("User", user);
        doc.SetMultiline("Description", description);
        return doc.ToText();
    }

    internal sealed class PerforceFormDocument
    {
        private List<string> _lines;

        private PerforceFormDocument(List<string> lines)
        {
            _lines = lines;
        }

        public static PerforceFormDocument Parse(string? raw)
        {
            string normalized = (raw ?? string.Empty)
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace('\r', '\n');
            return new PerforceFormDocument([.. normalized.Split('\n')]);
        }

        public string GetSingleLine(string fieldName)
        {
            int fieldIndex = FindFieldIndex(_lines, fieldName);
            if (fieldIndex < 0)
            {
                return string.Empty;
            }

            string line = _lines[fieldIndex];
            int separator = line.IndexOf(':');
            if (separator < 0 || separator == line.Length - 1)
            {
                return string.Empty;
            }

            return line[(separator + 1)..].Trim();
        }

        public string GetMultiline(string fieldName)
        {
            int startIndex = FindFieldIndex(_lines, fieldName);
            if (startIndex < 0)
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            for (int i = startIndex + 1; i < _lines.Count; i++)
            {
                string line = _lines[i];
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

        public void SetSingleLine(string fieldName, string? value)
        {
            string replacement = $"{fieldName}: {value?.Trim() ?? string.Empty}";
            int fieldIndex = FindFieldIndex(_lines, fieldName);
            if (fieldIndex >= 0)
            {
                _lines[fieldIndex] = replacement;
                return;
            }

            if (_lines.Count > 0 && _lines[^1].Length != 0)
            {
                _lines.Add(string.Empty);
            }

            _lines.Add(replacement);
        }

        public void SetMultiline(string fieldName, string? value)
        {
            var output = new List<string>(_lines.Count + 8);
            bool replaced = false;
            bool skippingOldBody = false;

            foreach (string line in _lines)
            {
                if (!replaced && string.Equals(line.Trim(), $"{fieldName}:", StringComparison.Ordinal))
                {
                    WriteMultilineBody(output, fieldName, value);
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

                WriteMultilineBody(output, fieldName, value);
            }

            _lines = output;
        }

        public void RemoveField(string fieldName)
        {
            var output = new List<string>(_lines.Count);
            bool skippingField = false;

            foreach (string line in _lines)
            {
                if (!skippingField && IsFieldLine(line, fieldName))
                {
                    skippingField = true;
                    continue;
                }

                if (skippingField)
                {
                    if (line.StartsWith('\t') || string.IsNullOrWhiteSpace(line))
                    {
                        continue;
                    }

                    skippingField = false;
                }

                output.Add(line);
            }

            _lines = output;
        }

        public string ToText() => string.Join('\n', _lines);

        private static void WriteMultilineBody(List<string> output, string fieldName, string? value)
        {
            output.Add($"{fieldName}:");
            foreach (string valueLine in NormalizeMultilineValue(value))
            {
                output.Add($"\t{valueLine}");
            }

            output.Add(string.Empty);
        }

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

        private static bool IsFieldLine(string line, string fieldName) =>
            line.StartsWith($"{fieldName}:", StringComparison.Ordinal);
    }

    private static IEnumerable<string> NormalizeMultilineValue(string? value) =>
        (value ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');
}
