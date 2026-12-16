using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using B4U.Perforce.Models;
using SerilogTimings.Extensions;

namespace B4U.Perforce;

/// <summary>
/// Branch spec, interchanges, and integration Perforce service extensions.
/// </summary>
public static partial class PerforceServiceExtensions
{
    /// <summary>
    /// Lists branch specifications on the server.
    /// </summary>
    public static async Task<IReadOnlyList<BranchRecord>> BranchesAsync(
        this PerforceService svc,
        string? nameFilter = null,
        string? ownerFilter = null,
        int maxResults = 0,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(BranchesAsync));

        var args = new List<string>();
        if (maxResults > 0)
        {
            args.Add("-m");
            args.Add(maxResults.ToString());
        }

        if (!string.IsNullOrWhiteSpace(ownerFilter))
        {
            args.Add("-u");
            args.Add(ownerFilter);
        }

        if (!string.IsNullOrWhiteSpace(nameFilter))
        {
            args.Add("-e");
            args.Add(nameFilter);
        }

        string? output = await svc.RunAsync("branches", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<BranchRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(BranchesAsync));
    }

    /// <summary>
    /// Gets a branch spec form by name.
    /// </summary>
    public static async Task<BranchSpecRecord?> GetBranchSpecAsync(
        this PerforceService svc,
        string branchName,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(GetBranchSpecAsync));

        if (string.IsNullOrWhiteSpace(branchName))
        {
            return null;
        }

        string? raw = await svc.RunRawAsync("branch", ["-o", branchName]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        return new BranchSpecRecord
        {
            Branch = PerforceFormUtilities.ReadSingleField(raw, "Branch"),
            Owner = PerforceFormUtilities.ReadSingleField(raw, "Owner"),
            Description = PerforceFormUtilities.ReadMultilineField(raw, "Description"),
            Options = PerforceFormUtilities.ReadSingleField(raw, "Options"),
            ViewText = PerforceFormUtilities.ReadMultilineField(raw, "View"),
            Update = PerforceFormUtilities.ReadSingleField(raw, "Update"),
            Access = PerforceFormUtilities.ReadSingleField(raw, "Access")
        };
    }

    /// <summary>
    /// Creates or updates a branch spec.
    /// </summary>
    public static async Task<SpecSaveResult> SaveBranchSpecAsync(
        this PerforceService svc,
        BranchSpecRecord spec,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(SaveBranchSpecAsync));

        var result = new SpecSaveResult();
        if (string.IsNullOrWhiteSpace(spec.Branch))
        {
            result.Message = "Branch name is required.";
            return result;
        }

        string? template = await svc.RunRawAsync("branch", ["-o", spec.Branch]).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(template))
        {
            result.Message = $"Failed to load branch template for '{spec.Branch}'.";
            return result;
        }

        string updatedSpec = template;
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Branch", spec.Branch);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Owner", spec.Owner);
        updatedSpec = PerforceFormUtilities.ReplaceSingleLineField(updatedSpec, "Options", spec.Options);
        updatedSpec = PerforceFormUtilities.ReplaceMultilineField(updatedSpec, "Description", spec.Description);
        updatedSpec = PerforceFormUtilities.ReplaceMultilineField(updatedSpec, "View", spec.ViewText);

        return await SaveSpecAsync(svc, "branch", updatedSpec).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes a branch spec by name.
    /// </summary>
    public static async Task<bool> DeleteBranchSpecAsync(
        this PerforceService svc,
        string branchName,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(DeleteBranchSpecAsync));

        if (string.IsNullOrWhiteSpace(branchName))
        {
            return false;
        }

        try
        {
            await svc.RunRawAsync("branch", ["-d", branchName]).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            svc.Logger.Error(ex, "Failed to delete branch spec '{BranchName}'", branchName);
            return false;
        }
    }

    /// <summary>
    /// Lists changelists pending integration using a branch spec.
    /// </summary>
    public static async Task<IReadOnlyList<InterchangeRecord>> InterchangesAsync(
        this PerforceService svc,
        string branchSpec,
        bool reverse = false,
        int maxResults = 0,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(InterchangesAsync));

        if (string.IsNullOrWhiteSpace(branchSpec))
        {
            return [];
        }

        var args = new List<string>();
        if (maxResults > 0)
        {
            args.Add("-m");
            args.Add(maxResults.ToString());
        }

        args.Add("-b");
        args.Add(branchSpec);

        if (reverse)
        {
            args.Add("-r");
        }

        string? output = await svc.RunAsync("interchanges", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<InterchangeRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(InterchangesAsync));
    }

    /// <summary>
    /// Lists changelists pending integration between two depot paths.
    /// </summary>
    public static async Task<IReadOnlyList<InterchangeRecord>> InterchangesByPathAsync(
        this PerforceService svc,
        string fromPath,
        string toPath,
        int maxResults = 0,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(InterchangesByPathAsync));

        if (string.IsNullOrWhiteSpace(fromPath) || string.IsNullOrWhiteSpace(toPath))
        {
            return [];
        }

        var args = new List<string>();
        if (maxResults > 0)
        {
            args.Add("-m");
            args.Add(maxResults.ToString());
        }

        args.Add(fromPath);
        args.Add(toPath);

        string? output = await svc.RunAsync("interchanges", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<InterchangeRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(InterchangesByPathAsync));
    }

    /// <summary>
    /// Lists integration records for a depot path.
    /// </summary>
    public static async Task<IReadOnlyList<IntegratedRecord>> IntegratedAsync(
        this PerforceService svc,
        string depotPath,
        CancellationToken cancellationToken = default)
    {
        return await IntegratedAsync(
            svc,
            depotPath,
            new PerforceIntegratedQueryOptions(),
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Lists integration records for a depot path with explicit query options.
    /// </summary>
    public static async Task<IReadOnlyList<IntegratedRecord>> IntegratedAsync(
        this PerforceService svc,
        string depotPath,
        PerforceIntegratedQueryOptions options,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(IntegratedAsync));

        if (string.IsNullOrWhiteSpace(depotPath))
        {
            return [];
        }

        var args = new List<string>(5);
        if (options.IntoOnly)
        {
            args.Add("--into-only");
        }

        if (options.MaxResults > 0)
        {
            args.Add("-m");
            args.Add(options.MaxResults.ToString());
        }

        args.Add(depotPath);

        string? output = await svc.RunAsync("integrated", args.ToArray()).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<IntegratedRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(IntegratedAsync));
    }

    /// <summary>
    /// Previews an integration using a branch spec (dry run, -n flag).
    /// </summary>
    public static async Task<IReadOnlyList<IntegratePreviewRecord>> IntegratePreviewAsync(
        this PerforceService svc,
        string branchSpec,
        bool reverse = false,
        string? targetChangelist = null,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(IntegratePreviewAsync));

        if (string.IsNullOrWhiteSpace(branchSpec))
        {
            return [];
        }

        var args = new List<string> { "-n" };

        if (!string.IsNullOrWhiteSpace(targetChangelist))
        {
            args.Add("-c");
            args.Add(targetChangelist);
        }

        args.Add("-b");
        args.Add(branchSpec);

        if (reverse)
        {
            args.Add("-r");
        }

        IReadOnlyList<System.Text.Json.JsonElement> records =
            await svc.RunRecordsAsync("integrate", args, cancellationToken).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<IntegratePreviewRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(IntegratePreviewAsync));
    }

    /// <summary>
    /// Previews an integration between explicit source and target file specifications.
    /// </summary>
    public static Task<IReadOnlyList<IntegratePreviewRecord>> IntegratePreviewAsync(
        this PerforceService svc,
        string sourcePath,
        string targetPath,
        string? targetChangelist = null,
        CancellationToken cancellationToken = default) =>
        PreviewPathsAsync(svc, "integrate", sourcePath, targetPath, targetChangelist, cancellationToken);

    /// <summary>
    /// Previews a copy using a branch spec.
    /// </summary>
    public static async Task<IReadOnlyList<IntegratePreviewRecord>> CopyPreviewAsync(
        this PerforceService svc,
        string branchSpec,
        bool reverse = false,
        string? targetChangelist = null,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(CopyPreviewAsync));
        if (string.IsNullOrWhiteSpace(branchSpec))
        {
            return [];
        }

        var args = new List<string> { "-n" };
        if (!string.IsNullOrWhiteSpace(targetChangelist))
        {
            args.Add("-c");
            args.Add(targetChangelist);
        }

        args.Add("-b");
        args.Add(branchSpec);
        if (reverse)
        {
            args.Add("-r");
        }

        IReadOnlyList<System.Text.Json.JsonElement> records =
            await svc.RunRecordsAsync("copy", args, cancellationToken).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<IntegratePreviewRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(CopyPreviewAsync));
    }

    /// <summary>
    /// Previews a copy between explicit source and target file specifications.
    /// </summary>
    public static Task<IReadOnlyList<IntegratePreviewRecord>> CopyPreviewAsync(
        this PerforceService svc,
        string sourcePath,
        string targetPath,
        string? targetChangelist = null,
        CancellationToken cancellationToken = default) =>
        PreviewPathsAsync(svc, "copy", sourcePath, targetPath, targetChangelist, cancellationToken);

    private static async Task<IReadOnlyList<IntegratePreviewRecord>> PreviewPathsAsync(
        PerforceService svc,
        string command,
        string sourcePath,
        string targetPath,
        string? targetChangelist,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || string.IsNullOrWhiteSpace(targetPath))
        {
            return [];
        }

        var args = new List<string> { "-n" };
        if (!string.IsNullOrWhiteSpace(targetChangelist))
        {
            args.Add("-c");
            args.Add(targetChangelist);
        }

        args.Add(sourcePath);
        args.Add(targetPath);

        IReadOnlyList<System.Text.Json.JsonElement> records =
            await svc.RunRecordsAsync(command, args, cancellationToken).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseRecords<IntegratePreviewRecord>(
            records,
            svc.SerializerOptions,
            svc.Logger,
            nameof(PreviewPathsAsync));
    }

    /// <summary>
    /// Executes an integration using a branch spec.
    /// </summary>
    public static async Task<string?> IntegrateWithBranchAsync(
        this PerforceService svc,
        string branchSpec,
        bool reverse = false,
        string? targetChangelist = null,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(IntegrateWithBranchAsync));

        if (string.IsNullOrWhiteSpace(branchSpec))
        {
            return null;
        }

        var args = new List<string>();

        if (!string.IsNullOrWhiteSpace(targetChangelist))
        {
            args.Add("-c");
            args.Add(targetChangelist);
        }

        args.Add("-b");
        args.Add(branchSpec);

        if (reverse)
        {
            args.Add("-r");
        }

        return await svc.RunRawAsync("integrate", args, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Copies files using a branch spec (no resolve needed).
    /// </summary>
    public static async Task<string?> CopyWithBranchAsync(
        this PerforceService svc,
        string branchSpec,
        bool reverse = false,
        string? targetChangelist = null,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(CopyWithBranchAsync));

        if (string.IsNullOrWhiteSpace(branchSpec))
        {
            return null;
        }

        var args = new List<string>();

        if (!string.IsNullOrWhiteSpace(targetChangelist))
        {
            args.Add("-c");
            args.Add(targetChangelist);
        }

        args.Add("-b");
        args.Add(branchSpec);

        if (reverse)
        {
            args.Add("-r");
        }

        return await svc.RunRawAsync("copy", args, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Gets stream integration status.
    /// </summary>
    public static async Task<IstatRecord?> IstatAsync(
        this PerforceService svc,
        string stream,
        CancellationToken cancellationToken = default)
    {
        using var _ = svc.Logger.TimeOperation(nameof(IstatAsync));

        if (string.IsNullOrWhiteSpace(stream))
        {
            return null;
        }

        string? output = await svc.RunAsync("istat", [stream]).ConfigureAwait(false);
        return PerforceJsonRecordParser.ParseSingle<IstatRecord>(
            output,
            svc.SerializerOptions,
            svc.Logger,
            nameof(IstatAsync));
    }
}
