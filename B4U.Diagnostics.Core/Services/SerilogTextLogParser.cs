using System.Globalization;
using System.Text.RegularExpressions;
using B4U.Diagnostics.Core.Models;

namespace B4U.Diagnostics.Core.Services;

/// <summary>
/// Parses B4U's configured Serilog text output format.
/// </summary>
public sealed class SerilogTextLogParser
{
    private static readonly Regex LinePattern = new(
        @"^(?<timestamp>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3}) \[(?<level>[A-Z]{3})\] (?<source>.*?) - (?<message>.*)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Attempts to parse a single log line.
    /// </summary>
    public DiagnosticLogEntry ParseLine(long sequence, string line, string filePath)
    {
        Match match = LinePattern.Match(line);
        if (!match.Success)
        {
            return new DiagnosticLogEntry(
                sequence,
                null,
                DiagnosticLogLevel.Unknown,
                string.Empty,
                line,
                line,
                filePath,
                IsContinuation: true);
        }

        DateTimeOffset? timestamp = null;
        if (DateTime.TryParseExact(
                match.Groups["timestamp"].Value,
                "yyyy-MM-dd HH:mm:ss.fff",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,
                out DateTime parsedTimestamp))
        {
            timestamp = new DateTimeOffset(parsedTimestamp);
        }

        string levelText = match.Groups["level"].Value;
        return new DiagnosticLogEntry(
            sequence,
            timestamp,
            ParseLevel(levelText),
            match.Groups["source"].Value,
            match.Groups["message"].Value,
            line,
            filePath,
            IsContinuation: false);
    }

    private static DiagnosticLogLevel ParseLevel(string level) =>
        level switch
        {
            "VRB" => DiagnosticLogLevel.Verbose,
            "DBG" => DiagnosticLogLevel.Debug,
            "INF" => DiagnosticLogLevel.Information,
            "WRN" => DiagnosticLogLevel.Warning,
            "ERR" => DiagnosticLogLevel.Error,
            "FTL" => DiagnosticLogLevel.Fatal,
            _ => DiagnosticLogLevel.Unknown
        };
}
