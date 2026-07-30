using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Serilog;
using B4U.Models.MergeCopy;
using B4U.Perforce;
using B4U.Services.Base;

namespace B4U.Services;

/// <summary>
/// Orchestrates merge/copy/integrate operation execution.
/// </summary>
public sealed class MergeOperationService : IMergeOperationService
{
    private readonly PerforceService _p4;
    private readonly ILogger _logger;

    public MergeOperationService(PerforceService p4, ILogger logger)
    {
        _p4 = p4;
        _logger = logger;
    }

    public async Task<MergeOperationResult> ExecuteAsync(
        MergeOperationRequest request,
        CancellationToken ct = default)
    {
        string? validationError = ValidateRequest(request);
        if (validationError is not null)
        {
            return MergeOperationResult.Error(validationError);
        }

        try
        {
            string? rawOutput = request.Type switch
            {
                MergeOperationType.Integrate => await ExecuteIntegrateAsync(request, ct).ConfigureAwait(false),
                MergeOperationType.Copy => await ExecuteCopyAsync(request, ct).ConfigureAwait(false),
                MergeOperationType.Merge => await ExecuteMergeAsync(request, ct).ConfigureAwait(false),
                _ => throw new ArgumentOutOfRangeException(nameof(request), $"Unknown operation type: {request.Type}")
            };

            return ParseResult(rawOutput ?? string.Empty);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to execute {Type} operation", request.Type);
            return MergeOperationResult.Error(ex.Message);
        }
    }

    public Task<MergeOperationResult> PreviewAsync(
        MergeOperationRequest request,
        CancellationToken ct = default)
    {
        return PreviewCoreAsync(new MergeOperationRequest
        {
            Type = request.Type,
            BranchSpec = request.BranchSpec,
            FromPath = request.FromPath,
            ToPath = request.ToPath,
            TargetChangelist = request.TargetChangelist,
            Reverse = request.Reverse,
            PreviewOnly = true
        }, ct);
    }

    private async Task<MergeOperationResult> PreviewCoreAsync(
        MergeOperationRequest request,
        CancellationToken ct)
    {
        string? validationError = ValidateRequest(request);
        if (validationError is not null)
        {
            return MergeOperationResult.Error(validationError);
        }

        if (string.IsNullOrWhiteSpace(request.BranchSpec))
        {
            return await ExecuteAsync(request, ct).ConfigureAwait(false);
        }

        try
        {
            IReadOnlyList<B4U.Perforce.Records.IntegratePreviewRecord> files = request.Type switch
            {
                MergeOperationType.Integrate => await _p4.IntegratePreviewAsync(
                    request.BranchSpec, request.Reverse, request.TargetChangelist, ct).ConfigureAwait(false),
                MergeOperationType.Copy => await _p4.CopyPreviewAsync(
                    request.BranchSpec, request.Reverse, request.TargetChangelist, ct).ConfigureAwait(false),
                _ => throw new InvalidOperationException("Classic branch mappings support Integrate and Copy operations.")
            };

            return new MergeOperationResult
            {
                Success = true,
                FilesAffected = files.Count,
                PreviewFiles = files,
                TargetChangelist = request.TargetChangelist
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to preview {Type} operation", request.Type);
            return MergeOperationResult.Error(ex.Message);
        }
    }

    private static string? ValidateRequest(MergeOperationRequest request)
    {
        bool hasBranchSpec = !string.IsNullOrWhiteSpace(request.BranchSpec);
        bool hasPaths = !string.IsNullOrWhiteSpace(request.FromPath) && !string.IsNullOrWhiteSpace(request.ToPath);

        if (!hasBranchSpec && !hasPaths)
        {
            return "Either a branch spec or source/target paths must be specified.";
        }

        return null;
    }

    private Task<string?> ExecuteIntegrateAsync(MergeOperationRequest request, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(request.BranchSpec))
        {
            if (request.PreviewOnly)
            {
                // Preview returns structured records, but for the result model we still want raw output
                return _p4.RunRawAsync(
                    "integrate",
                    BuildBranchArgs("-n", request.BranchSpec, request.Reverse, request.TargetChangelist),
                    ct);
            }

            return _p4.IntegrateWithBranchAsync(request.BranchSpec, request.Reverse, request.TargetChangelist, ct);
        }

        // Path-based integrate
        return _p4.RunRawAsync(
            "integrate",
            BuildPathArgs(request.FromPath!, request.ToPath!, request.TargetChangelist, request.PreviewOnly),
            ct);
    }

    private Task<string?> ExecuteCopyAsync(MergeOperationRequest request, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(request.BranchSpec))
        {
            if (request.PreviewOnly)
            {
                return _p4.RunRawAsync(
                    "copy",
                    BuildBranchArgs("-n", request.BranchSpec, request.Reverse, request.TargetChangelist),
                    ct);
            }

            return _p4.CopyWithBranchAsync(request.BranchSpec, request.Reverse, request.TargetChangelist, ct);
        }

        // Path-based copy
        return _p4.RunRawAsync(
            "copy",
            BuildPathArgs(request.FromPath!, request.ToPath!, request.TargetChangelist, request.PreviewOnly),
            ct);
    }

    private Task<string?> ExecuteMergeAsync(MergeOperationRequest request, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(request.FromPath))
        {
            if (request.PreviewOnly)
            {
                return _p4.RunRawAsync(
                    "merge",
                    BuildPathArgs(request.FromPath!, request.ToPath!, request.TargetChangelist, preview: true),
                    ct);
            }

            return _p4.MergeFromStreamAsync(request.FromPath!, request.ToPath!, request.TargetChangelist, ct);
        }

        return Task.FromResult<string?>("Merge requires source path.");
    }

    private static string[] BuildBranchArgs(string? extraFlag, string branchSpec, bool reverse, string? changelist)
    {
        var args = new System.Collections.Generic.List<string>();
        if (extraFlag is not null)
        {
            args.Add(extraFlag);
        }

        if (!string.IsNullOrWhiteSpace(changelist))
        {
            args.Add("-c");
            args.Add(changelist);
        }

        args.Add("-b");
        args.Add(branchSpec);

        if (reverse)
        {
            args.Add("-r");
        }

        return args.ToArray();
    }

    private static string[] BuildPathArgs(string from, string to, string? changelist, bool preview)
    {
        var args = new System.Collections.Generic.List<string>();
        if (preview)
        {
            args.Add("-n");
        }

        if (!string.IsNullOrWhiteSpace(changelist))
        {
            args.Add("-c");
            args.Add(changelist);
        }

        args.Add(from);
        args.Add(to);
        return args.ToArray();
    }

    private static MergeOperationResult ParseResult(string rawOutput)
    {
        if (string.IsNullOrWhiteSpace(rawOutput))
        {
            return new MergeOperationResult
            {
                Success = true,
                RawOutput = rawOutput,
                FilesAffected = 0
            };
        }

        // Count file actions in output (lines containing depot paths with # revision markers)
        int filesAffected = 0;
        int filesResolve = 0;
        string? targetCl = null;

        foreach (string line in rawOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            string trimmed = line.Trim();

            if (trimmed.Contains("//") && trimmed.Contains("#"))
            {
                filesAffected++;
            }

            if (trimmed.Contains("must resolve", StringComparison.OrdinalIgnoreCase)
                || trimmed.Contains("needs resolve", StringComparison.OrdinalIgnoreCase))
            {
                filesResolve++;
            }

            // "Change 12345 created" or similar
            Match clMatch = Regex.Match(trimmed, @"[Cc]hange\s+(\d+)", RegexOptions.None);
            if (clMatch.Success && targetCl is null)
            {
                targetCl = clMatch.Groups[1].Value;
            }
        }

        bool hasError = rawOutput.Contains("error", StringComparison.OrdinalIgnoreCase)
            && !rawOutput.Contains("no such", StringComparison.OrdinalIgnoreCase);

        return new MergeOperationResult
        {
            Success = !hasError,
            RawOutput = rawOutput,
            FilesAffected = filesAffected,
            FilesNeedingResolve = filesResolve,
            TargetChangelist = targetCl,
            ErrorMessage = hasError ? rawOutput : null
        };
    }
}
