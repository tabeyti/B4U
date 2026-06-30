using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using B4U.Services.Base;
using Serilog;
using ILogger = Serilog.ILogger;

namespace B4U.Services;

/// <summary>
/// Opens documentation files and URLs.
/// </summary>
public sealed class DocumentationService : IDocumentationService
{
    private const string PublicDocumentationBaseUrl = "https://tabeyti.github.io/B4U/";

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
            OpenViaShell(resolvedTarget);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed opening documentation target {Target}", target);
            await _notificationService.NotifyError(ex, "Failed to open documentation");
        }
    }

    private static void OpenViaShell(string resolvedTarget)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = resolvedTarget,
            UseShellExecute = true
        });
    }

    internal static string ResolveTarget(string target)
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

        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        string repoTargetPath = Path.GetFullPath(Path.Combine(repoRoot, target));
        if (TryCreatePublicDocumentationUrl(target, out string? publicDocumentationUrl))
        {
            return publicDocumentationUrl ?? string.Empty;
        }

        return repoTargetPath;
    }

    private static bool TryNormalizeDocumentationRoute(string target, out string? route)
    {
        route = null;
        string normalizedTarget = target.Replace('\\', '/').Trim();
        bool isDocumentationRoute = false;
        if (string.IsNullOrWhiteSpace(normalizedTarget))
        {
            return false;
        }

        if (normalizedTarget.StartsWith("/", StringComparison.Ordinal))
        {
            normalizedTarget = normalizedTarget.Substring(1);
        }

        if (normalizedTarget.StartsWith("docfx/", StringComparison.OrdinalIgnoreCase))
        {
            isDocumentationRoute = true;
            normalizedTarget = normalizedTarget.Substring("docfx/".Length);
        }

        if (normalizedTarget.Equals("index.html", StringComparison.OrdinalIgnoreCase)
            || normalizedTarget.Equals("index.md", StringComparison.OrdinalIgnoreCase)
            || normalizedTarget.Length == 0)
        {
            route = string.Empty;
            return true;
        }

        if (normalizedTarget.StartsWith("articles/", StringComparison.OrdinalIgnoreCase))
        {
            isDocumentationRoute = true;
            normalizedTarget = normalizedTarget.Substring("articles/".Length);
        }

        if (normalizedTarget.StartsWith("docs/", StringComparison.OrdinalIgnoreCase))
        {
            isDocumentationRoute = true;
            normalizedTarget = normalizedTarget.Substring("docs/".Length);
        }

        normalizedTarget = normalizedTarget.Trim('/');
        if (normalizedTarget.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
            || normalizedTarget.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            int extensionStart = normalizedTarget.LastIndexOf('.');
            normalizedTarget = normalizedTarget[..extensionStart];
        }

        if (normalizedTarget.Equals("index", StringComparison.OrdinalIgnoreCase))
        {
            route = string.Empty;
            return true;
        }

        if (normalizedTarget.Equals("README", StringComparison.OrdinalIgnoreCase))
        {
            route = string.Empty;
            return true;
        }

        if (!isDocumentationRoute)
        {
            return false;
        }

        if (normalizedTarget.EndsWith("/README", StringComparison.OrdinalIgnoreCase))
        {
            normalizedTarget = normalizedTarget[..^"/README".Length];
        }

        route = normalizedTarget;
        return true;
    }

    private static bool TryCreatePublicDocumentationUrl(string target, out string? resolvedTarget)
    {
        resolvedTarget = null;

        if (!TryNormalizeDocumentationRoute(target, out string? route))
        {
            return false;
        }

        string relativePath = string.IsNullOrWhiteSpace(route) ? "docs/" : $"docs/{route.Trim('/')}/";
        resolvedTarget = new Uri(new Uri(PublicDocumentationBaseUrl), relativePath).AbsoluteUri;
        return true;
    }
}
