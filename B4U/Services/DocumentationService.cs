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

        if (TryResolveDocSiteTarget(target, out string? docSiteTarget))
        {
            return docSiteTarget;
        }

        if (TryResolveBundledDocTarget(target, out string? bundledTarget))
        {
            return bundledTarget;
        }

        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        string repoTargetPath = Path.GetFullPath(Path.Combine(repoRoot, target));
        if (File.Exists(repoTargetPath))
        {
            return repoTargetPath;
        }

        if (TryResolveSourceMarkdownFallback(target, repoRoot, out string? markdownFallback))
        {
            return markdownFallback;
        }

        return repoTargetPath;
    }

    private static bool TryResolveDocSiteTarget(string target, out string? resolvedTarget)
    {
        resolvedTarget = null;

        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

        string[] docSiteRoots =
        [
            Path.Combine(AppContext.BaseDirectory, "docs"),
            Path.Combine(repoRoot, "_site")
        ];

        string normalizedTarget = target.Replace('\\', '/');
        if (normalizedTarget.StartsWith("docfx/", StringComparison.OrdinalIgnoreCase))
        {
            normalizedTarget = normalizedTarget.Substring("docfx/".Length);
        }

        if (normalizedTarget.StartsWith("/", StringComparison.Ordinal))
        {
            normalizedTarget = normalizedTarget.Substring(1);
        }

        if (normalizedTarget.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            normalizedTarget = Path.ChangeExtension(normalizedTarget, ".html").Replace('\\', '/');
        }
        else if (string.IsNullOrEmpty(Path.GetExtension(normalizedTarget)))
        {
            normalizedTarget += ".html";
        }

        foreach (string docSiteRoot in docSiteRoots)
        {
            if (!Directory.Exists(docSiteRoot))
            {
                continue;
            }

            string candidate = Path.Combine(docSiteRoot, normalizedTarget.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate))
            {
                resolvedTarget = candidate;
                return true;
            }

            if (normalizedTarget.EndsWith("README.html", StringComparison.OrdinalIgnoreCase))
            {
                string indexCandidate = Path.Combine(
                    docSiteRoot,
                    normalizedTarget.Replace("README.html", "index.html", StringComparison.OrdinalIgnoreCase)
                        .Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(indexCandidate))
                {
                    resolvedTarget = indexCandidate;
                    return true;
                }
            }
        }

        return false;
    }

    private static bool TryResolveSourceMarkdownFallback(string target, string repoRoot, out string? resolvedTarget)
    {
        resolvedTarget = null;

        string normalizedTarget = target.Replace('\\', '/');
        if (!normalizedTarget.StartsWith("docfx/", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!normalizedTarget.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        string markdownTarget = Path.ChangeExtension(normalizedTarget, ".md")!;
        string candidatePath = Path.GetFullPath(Path.Combine(repoRoot, markdownTarget));
        if (!File.Exists(candidatePath))
        {
            return false;
        }

        resolvedTarget = candidatePath;
        return true;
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
