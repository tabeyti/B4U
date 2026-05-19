using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using B4U.Services.Base;
using Serilog;

namespace B4U.Services;

/// <summary>
/// Opens local documentation files and URLs.
/// </summary>
public sealed class DocumentationService : IDocumentationService
{
    private readonly ILogger _logger;
    private readonly INotificationService _notificationService;

    /// <summary>
    /// Initializes a new instance of the <see cref="DocumentationService"/> class.
    /// </summary>
    public DocumentationService(ILogger logger, INotificationService notificationService)
    {
        _logger = logger;
        _notificationService = notificationService;
    }

    /// <inheritdoc />
    public async Task OpenAsync(string target)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            await _notificationService.NotifyWarning("Documentation target is empty.");
            return;
        }

        try
        {
            string resolvedTarget = ResolveTarget(target);
            Process.Start(new ProcessStartInfo
            {
                FileName = resolvedTarget,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed opening documentation target {Target}", target);
            await _notificationService.NotifyError(ex, "Failed to open documentation");
        }
    }

    private static string ResolveTarget(string target)
    {
        if (Uri.TryCreate(target, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            return target;
        }

        if (Path.IsPathRooted(target))
        {
            return target;
        }

        if (TryResolveBundledDocTarget(target, out string? bundledTarget))
        {
            return bundledTarget;
        }

        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        return Path.GetFullPath(Path.Combine(repoRoot, target));
    }

    private static bool TryResolveBundledDocTarget(string target, out string? resolvedTarget)
    {
        resolvedTarget = null;

        string bundledDocsRoot = Path.Combine(AppContext.BaseDirectory, "docs");
        if (!Directory.Exists(bundledDocsRoot))
        {
            return false;
        }

        string normalizedTarget = target.Replace('\\', '/');
        if (normalizedTarget.StartsWith("docfx/", StringComparison.OrdinalIgnoreCase))
        {
            normalizedTarget = normalizedTarget.Substring("docfx/".Length);
        }

        string candidateRelativePath = normalizedTarget;
        if (candidateRelativePath.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            candidateRelativePath = Path.ChangeExtension(candidateRelativePath, ".html");
        }

        string candidatePath = Path.Combine(
            bundledDocsRoot,
            candidateRelativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(candidatePath))
        {
            resolvedTarget = candidatePath;
            return true;
        }

        if (candidateRelativePath.EndsWith("README.html", StringComparison.OrdinalIgnoreCase))
        {
            string indexCandidate = Path.Combine(
                bundledDocsRoot,
                candidateRelativePath.Replace("README.html", "index.html", StringComparison.OrdinalIgnoreCase)
                    .Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(indexCandidate))
            {
                resolvedTarget = indexCandidate;
                return true;
            }
        }

        return false;
    }
}
