using System.Text.Json;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Workspace (client) Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    public static async Task<IReadOnlyList<WorkspaceRecord>> WorkspacesAsync(
        this PerforceService svc,
        string? user = null,
        string? workspaceNameFilter = null,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(WorkspacesAsync));
        var results = new List<WorkspaceRecord>();
        var args = new List<string>();

        if (!string.IsNullOrWhiteSpace(user))
        {
            args.Add("-u");
            args.Add(user);
        }

        if (!string.IsNullOrWhiteSpace(workspaceNameFilter))
        {
            args.Add("-e");
            args.Add($"*{workspaceNameFilter}*");
        }

        IReadOnlyList<JsonElement> records = await svc.RunRecordsAsync("clients", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<WorkspaceRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(WorkspacesAsync));
    }

    public static async Task<IReadOnlyList<WorkspaceRecord>> StreamWorkspacesAsync(
        this PerforceService svc,
        string stream,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(StreamWorkspacesAsync));
        if (string.IsNullOrWhiteSpace(stream))
        {
            return [];
        }

        IReadOnlyList<JsonElement> records = await svc.RunRecordsAsync("clients", "-S", stream).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<WorkspaceRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(StreamWorkspacesAsync));
    }

    /// <summary>
    /// Gets full workspace spec for the provided workspace name using "p4 client -o".
    /// </summary>
    public static async Task<WorkspaceSpecRecord?> GetWorkspaceSpecAsync(
        this PerforceService svc,
        string workspaceName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(workspaceName))
        {
            return null;
        }

        string? raw = await svc.RunRawAsync("client", ["-o", workspaceName]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return ParseWorkspaceSpec(raw);
    }

    /// <summary>
    /// Saves a workspace spec by loading a template/existing spec and submitting it through "p4 client -i".
    /// </summary>
    public static async Task<WorkspaceSaveResult> SaveWorkspaceSpecAsync(
        this PerforceService svc,
        WorkspaceSpecRecord spec,
        CancellationToken cancellationToken = default)
    {
        var result = new WorkspaceSaveResult { Success = false };

        if (string.IsNullOrWhiteSpace(spec.Client))
        {
            result.Message = "Workspace name is required.";
            return result;
        }

        if (string.IsNullOrEmpty(svc.Port) || string.IsNullOrEmpty(svc.User) || string.IsNullOrEmpty(svc.Client))
        {
            result.Message = "Perforce connection not configured.";
            return result;
        }

        string? template = await svc.RunRawAsync("client", ["-o", spec.Client]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(template))
        {
            result.Message = $"Failed to load workspace template for '{spec.Client}'.";
            return result;
        }

        string updatedSpec = UpdateWorkspaceSpecText(template, spec);
        try
        {
            string? response = await svc.RunCliTextWithInputAsync(
                "client",
                ["-i"],
                () => updatedSpec.EndsWith('\n') ? updatedSpec : $"{updatedSpec}\n").ConfigureAwait(false);

            string message = response ?? string.Empty;
            if (string.IsNullOrWhiteSpace(message))
            {
                result.Message = $"No response returned while saving workspace '{spec.Client}'.";
                return result;
            }

            result.Success = !message.Contains("error", StringComparison.OrdinalIgnoreCase)
                && !message.Contains("can't", StringComparison.OrdinalIgnoreCase)
                && !message.Contains("failed", StringComparison.OrdinalIgnoreCase);
            result.Message = message;
            return result;
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to save workspace spec for {Workspace}", spec.Client);
            result.Message = ex.Message;
            return result;
        }
    }

    private static WorkspaceSpecRecord ParseWorkspaceSpec(string raw)
    {
        PerforceFormUtilities.PerforceFormDocument doc = PerforceFormUtilities.Parse(raw);
        return new WorkspaceSpecRecord
        {
            Client = doc.GetSingleLine("Client"),
            Owner = doc.GetSingleLine("Owner"),
            Host = doc.GetSingleLine("Host"),
            Root = doc.GetSingleLine("Root"),
            Stream = doc.GetSingleLine("Stream"),
            Options = doc.GetSingleLine("Options"),
            SubmitOptions = doc.GetSingleLine("SubmitOptions"),
            LineEnd = doc.GetSingleLine("LineEnd"),
            Description = doc.GetMultiline("Description"),
            ViewText = doc.GetMultiline("View")
        };
    }

    private static string UpdateWorkspaceSpecText(string originalSpec, WorkspaceSpecRecord spec)
    {
        PerforceFormUtilities.PerforceFormDocument doc = PerforceFormUtilities.Parse(originalSpec);
        doc.SetSingleLine("Client", spec.Client);
        if (!string.IsNullOrWhiteSpace(spec.Owner))
        {
            doc.SetSingleLine("Owner", spec.Owner);
        }
        doc.SetSingleLine("Host", spec.Host);
        doc.SetSingleLine("Root", spec.Root);
        doc.SetSingleLine("Stream", spec.Stream);
        if (!string.IsNullOrWhiteSpace(spec.Options))
        {
            doc.SetSingleLine("Options", spec.Options);
        }
        if (!string.IsNullOrWhiteSpace(spec.SubmitOptions))
        {
            doc.SetSingleLine("SubmitOptions", spec.SubmitOptions);
        }
        if (!string.IsNullOrWhiteSpace(spec.LineEnd))
        {
            doc.SetSingleLine("LineEnd", spec.LineEnd);
        }

        doc.SetMultiline("Description", spec.Description);
        doc.SetMultiline("View", spec.ViewText);
        return doc.ToText();
    }
}
