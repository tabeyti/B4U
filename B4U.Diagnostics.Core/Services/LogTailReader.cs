using B4U.Diagnostics.Core.Models;

namespace B4U.Diagnostics.Core.Services;

/// <summary>
/// Incrementally reads appended text from a log file and parses new lines.
/// </summary>
public sealed class LogTailReader
{
    private readonly SerilogTextLogParser _parser;
    private long _position;
    private long _sequence;

    /// <summary>
    /// Initializes a new instance of the <see cref="LogTailReader"/> class.
    /// </summary>
    public LogTailReader(SerilogTextLogParser parser)
    {
        _parser = parser;
    }

    /// <summary>
    /// Gets the current file path.
    /// </summary>
    public string? FilePath { get; private set; }

    /// <summary>
    /// Opens a log file and optionally starts reading from the end.
    /// </summary>
    public void Open(string filePath, bool startAtEnd)
    {
        FileInfo file = new(filePath);
        if (!file.Exists)
        {
            throw new FileNotFoundException("The log file does not exist.", filePath);
        }

        FilePath = file.FullName;
        _position = startAtEnd ? file.Length : 0;
        _sequence = 0;
    }

    /// <summary>
    /// Reads and parses lines appended since the previous read.
    /// </summary>
    public async Task<IReadOnlyList<DiagnosticLogEntry>> ReadNewEntriesAsync(CancellationToken cancellationToken)
    {
        if (FilePath is null)
        {
            return Array.Empty<DiagnosticLogEntry>();
        }

        FileInfo file = new(FilePath);
        if (!file.Exists)
        {
            return Array.Empty<DiagnosticLogEntry>();
        }

        if (file.Length < _position)
        {
            _position = 0;
        }

        if (file.Length == _position)
        {
            return Array.Empty<DiagnosticLogEntry>();
        }

        await using FileStream stream = new(
            FilePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            bufferSize: 64 * 1024,
            useAsync: true);
        stream.Seek(_position, SeekOrigin.Begin);

        using StreamReader reader = new(stream);
        List<DiagnosticLogEntry> entries = [];
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string? line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                break;
            }

            entries.Add(_parser.ParseLine(++_sequence, line, FilePath));
        }

        _position = stream.Position;
        return entries;
    }
}
