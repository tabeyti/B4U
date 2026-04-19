using B4U.Perforce.Json;
using System.Collections.Generic;

namespace B4U.Perforce.Records;

public class FileLogRecord
{
    public string DepotFile { get; set; } = string.Empty;

    [IndexedPrefix("rev")]
    public IReadOnlyList<long> Revisions { get; set; } = [];

    [IndexedPrefix("action")]
    public IReadOnlyList<string> Actions { get; set; } = [];

    [IndexedPrefix("change")]
    public IReadOnlyList<long> Changes { get; set; } = [];

    [IndexedPrefix("time")]
    public IReadOnlyList<long> Times { get; set; } = [];

    [IndexedPrefix("desc")]
    public IReadOnlyList<string> Descriptions { get; set; } = [];

    [IndexedPrefix("user")]
    public IReadOnlyList<string> Users { get; set; } = [];

    [IndexedPrefix("type")]
    public IReadOnlyList<string> FileTypes { get; set; } = [];
}

