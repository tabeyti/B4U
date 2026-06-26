using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using B4U.Services.Base;
using B4U.ViewModels;
using B4U.ViewModels.Dialogs;
using B4U.Views.Dialogs;
using Splat;
using Serilog;
using Ursa.Controls;
using ILogger = Serilog.ILogger;

namespace B4U.Services;

/// <summary>
/// Opens local documentation files and URLs.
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
            if (TryCreateWebViewUri(resolvedTarget, out Uri? webViewUri))
            {
                if (webViewUri is null)
                {
                    OpenViaShell(resolvedTarget);
                    return;
                }

                IDialogService? dialogService = Locator.Current.GetService<IDialogService>();
                if (dialogService != null)
                {
                    try
                    {
                        string title = GetDocumentationTitle(target, webViewUri);
                        var viewModel = new DocumentationWebViewDialogViewModel(_logger, _notificationService, webViewUri, title);
                        dialogService.Show<DocumentationWebViewDialogView, DocumentationWebViewDialogViewModel>(
                            viewModel,
                            new DialogOptions
                            {
                                Mode = DialogMode.None,
                                CanResize = true,
                                CanDragMove = true,
                                StartupLocation = Avalonia.Controls.WindowStartupLocation.CenterOwner
                            });
                        return;
                    }
                    catch (InvalidOperationException ex)
                    {
                        _logger.Warning(ex, "WebView unavailable for docs target {Target}. Falling back to shell.", target);
                    }
                    catch (Exception ex)
                    {
                        _logger.Warning(ex, "Failed showing docs in WebView for target {Target}. Falling back to shell.", target);
                    }
                }
            }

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

        if (TryResolveLocalSiteTarget(target, out string? localSiteTarget))
        {
            return localSiteTarget ?? string.Empty;
        }

        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        string repoTargetPath = Path.GetFullPath(Path.Combine(repoRoot, target));
        if (File.Exists(repoTargetPath))
        {
            return repoTargetPath;
        }

        if (TryResolveSourceMarkdownFallback(target, repoRoot, out string? markdownFallback))
        {
            return markdownFallback ?? string.Empty;
        }

        if (TryCreatePublicDocumentationUrl(target, out string? publicDocumentationUrl))
        {
            return publicDocumentationUrl ?? string.Empty;
        }

        return repoTargetPath;
    }

    private static bool TryCreateWebViewUri(string resolvedTarget, out Uri? uri)
    {
        uri = null;

        if (Uri.TryCreate(resolvedTarget, UriKind.Absolute, out Uri? absoluteUri))
        {
            if (absoluteUri.IsFile)
            {
                string extension = Path.GetExtension(absoluteUri.LocalPath);
                if (extension.Equals(".html", StringComparison.OrdinalIgnoreCase)
                    || extension.Equals(".htm", StringComparison.OrdinalIgnoreCase))
                {
                    uri = absoluteUri;
                    return true;
                }

                return false;
            }

            if (absoluteUri.Scheme == Uri.UriSchemeHttp || absoluteUri.Scheme == Uri.UriSchemeHttps)
            {
                uri = absoluteUri;
                return true;
            }
        }

        if (!Path.IsPathRooted(resolvedTarget))
        {
            return false;
        }

        string extensionForPath = Path.GetExtension(resolvedTarget);
        if (!extensionForPath.Equals(".html", StringComparison.OrdinalIgnoreCase)
            && !extensionForPath.Equals(".htm", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        uri = new Uri(resolvedTarget);
        return true;
    }

    private static string GetDocumentationTitle(string target, Uri resolvedUri)
    {
        string candidate = target;
        if (string.IsNullOrWhiteSpace(candidate) || candidate.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            candidate = resolvedUri.IsFile ? resolvedUri.LocalPath : resolvedUri.AbsoluteUri;
        }

        string fileName = Path.GetFileNameWithoutExtension(candidate.TrimEnd('/', '\\'));
        return string.IsNullOrWhiteSpace(fileName) ? "Documentation" : $"Documentation: {fileName}";
    }

    private static bool TryResolveLocalSiteTarget(string target, out string? resolvedTarget)
    {
        resolvedTarget = null;

        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));

        string[] docSiteRoots =
        [
            Path.Combine(repoRoot, "docs", "dist")
        ];

        if (!TryNormalizeDocumentationRoute(target, out string? route))
        {
            return false;
        }

        string normalizedTarget = string.IsNullOrWhiteSpace(route)
            ? "docs/index.html"
            : $"docs/{route.Replace('/', Path.DirectorySeparatorChar)}/index.html";

        foreach (string docSiteRoot in docSiteRoots)
        {
            if (!Directory.Exists(docSiteRoot))
            {
                continue;
            }

            string candidate = Path.Combine(docSiteRoot, normalizedTarget);
            if (File.Exists(candidate))
            {
                resolvedTarget = candidate;
                return true;
            }
        }

        return false;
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

    private static bool TryNormalizeDocumentationRoute(string target, out string? route)
    {
        route = null;
        string normalizedTarget = target.Replace('\\', '/').Trim();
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
            normalizedTarget = normalizedTarget.Substring("articles/".Length);
        }

        if (normalizedTarget.StartsWith("docs/", StringComparison.OrdinalIgnoreCase))
        {
            normalizedTarget = normalizedTarget.Substring("docs/".Length);
        }

        normalizedTarget = normalizedTarget.Trim('/');
        if (normalizedTarget.EndsWith(".html", StringComparison.OrdinalIgnoreCase)
            || normalizedTarget.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            int extensionStart = normalizedTarget.LastIndexOf('.');
            normalizedTarget = normalizedTarget[..extensionStart];
        }

        if (normalizedTarget.Equals("README", StringComparison.OrdinalIgnoreCase))
        {
            route = string.Empty;
            return true;
        }

        if (normalizedTarget.EndsWith("/README", StringComparison.OrdinalIgnoreCase))
        {
            normalizedTarget = normalizedTarget[..^"/README".Length];
        }

        route = normalizedTarget;
        return true;
    }

    private static bool TryResolveSourceMarkdownFallback(string target, string repoRoot, out string? resolvedTarget)
    {
        resolvedTarget = null;

        string normalizedTarget = target.Replace('\\', '/');
        if (!normalizedTarget.StartsWith("docfx/", StringComparison.OrdinalIgnoreCase)
            && !normalizedTarget.StartsWith("docs/", StringComparison.OrdinalIgnoreCase))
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
            string migratedTarget = normalizedTarget.StartsWith("docfx/", StringComparison.OrdinalIgnoreCase)
                ? normalizedTarget.Substring("docfx/".Length)
                : normalizedTarget.Substring("docs/".Length);
            if (migratedTarget.StartsWith("articles/", StringComparison.OrdinalIgnoreCase))
            {
                migratedTarget = migratedTarget.Substring("articles/".Length);
            }

            string migratedMarkdownTarget = Path.ChangeExtension(migratedTarget, ".md")!;
            candidatePath = Path.GetFullPath(Path.Combine(repoRoot, "docs", "src", "content", "docs", migratedMarkdownTarget));
        }

        if (!File.Exists(candidatePath))
        {
            return false;
        }

        resolvedTarget = candidatePath;
        return true;
    }
}
