using System.Text.RegularExpressions;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// File listing Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    public static async Task<IReadOnlyList<FilesFileRecord>> FilesAsync(this PerforceService svc, string pathSpec, CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(FilesAsync));
        var results = new List<FilesFileRecord>();

        if (string.IsNullOrWhiteSpace(pathSpec))
        {
            return results;
        }

        string? output = await svc.RunRawAsync("files", [pathSpec]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output))
        {
            return results;
        }

        foreach (string line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            Match match = Regex.Match(
                line.Trim(),
                @"^(?<depot>//.+)#(?<rev>\d+)\s+-\s+(?<action>\w+)\s+change\s+(?<change>\d+)\s+\((?<type>[^)]+)\)$",
                RegexOptions.IgnoreCase);

            if (!match.Success)
            {
                continue;
            }

            results.Add(new FilesFileRecord
            {
                DepotFile = match.Groups["depot"].Value,
                Rev = match.Groups["rev"].Value,
                Action = match.Groups["action"].Value,
                Change = match.Groups["change"].Value,
                Type = match.Groups["type"].Value
            });
        }

        return results;
    }
}
