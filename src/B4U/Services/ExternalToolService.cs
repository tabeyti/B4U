using B4U.Configuration;
using B4U.Models;
using B4U.Services.Base;
using B4U.Services.ExternalTools;
using ReactiveUI;
using Serilog;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using SystemUnit = System.Reactive.Unit;

namespace B4U.Services;

/// <summary>
/// Service for managing and executing external tool definitions.
/// Supports variable substitution, hot-reload, and process execution.
/// </summary>
public class ExternalToolService : IExternalToolService, IDisposable
{
    private readonly ILogger _logger;
    private readonly ExternalToolSettings _settings;
    private readonly IExternalToolProcessStartInfoFactory _processStartInfoFactory;
    private readonly Subject<SystemUnit> _toolsChangedSubject = new();
    private FileSystemWatcher? _fileWatcher;
    private bool _isDisposed;

    public IReadOnlyList<ExternalToolDefinition> Tools => _settings.Tools.AsReadOnly();
    public IObservable<SystemUnit> ToolsChanged => _toolsChangedSubject.AsObservable();
    public bool HasSubmitOverride => !string.IsNullOrWhiteSpace(_settings.SubmitOverrideToolId)
        && _settings.Tools.Any(t => t.Id == _settings.SubmitOverrideToolId && t.IsEnabled);
    public ExternalToolOverrideBehavior SubmitOverrideBehavior => _settings.SubmitOverrideBehavior;

    public ExternalToolService(
        ILogger logger,
        ExternalToolSettings settings,
        IExternalToolProcessStartInfoFactory? processStartInfoFactory = null)
    {
        _logger = logger;
        _settings = settings;
        _processStartInfoFactory = processStartInfoFactory ?? ExternalToolProcessStartInfoFactories.CreateCurrent();
        SetupFileWatcher();
    }

    public IReadOnlyList<ExternalToolDefinition> GetToolsForContext(ExternalToolContext context)
    {
        return _settings.Tools
            .Where(t => t.IsEnabled && t.AddToContextMenu && t.ContextMenuPlacement.HasFlag(context))
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.Name)
            .ToList();
    }

    public IReadOnlyList<ExternalToolDefinition> GetToolsMenuItems()
    {
        return _settings.Tools
            .Where(t => t.IsEnabled && t.AddToToolsMenu)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.Name)
            .ToList();
    }

    public async Task<ExternalToolResult> ExecuteAsync(
        ExternalToolDefinition tool,
        ExternalToolExecutionContext context)
    {
        if (string.IsNullOrWhiteSpace(tool.Application))
        {
            return ExternalToolResult.Failed("Application path is not specified.");
        }

        string resolvedApplication = SubstituteVariables(tool.Application, context);
        string resolvedArguments = SubstituteVariables(tool.Arguments, context);
        string resolvedDirectory = SubstituteVariables(tool.InitialDirectory, context);

        _logger.Information(
            "Executing external tool '{ToolName}': {Application} {Arguments}",
            tool.Name, resolvedApplication, resolvedArguments);

        try
        {
            ProcessStartInfo startInfo = _processStartInfoFactory.CreateStartInfo(
                tool,
                resolvedApplication,
                resolvedArguments,
                resolvedDirectory);

            using Process? process = Process.Start(startInfo);
            if (process == null)
            {
                return ExternalToolResult.Failed("Failed to start process.");
            }

            Task<string>? stdoutTask = startInfo.RedirectStandardOutput
                ? process.StandardOutput.ReadToEndAsync()
                : null;
            Task<string>? stderrTask = startInfo.RedirectStandardError
                ? process.StandardError.ReadToEndAsync()
                : null;

            await process.WaitForExitAsync();

            string? stdout = stdoutTask != null ? await stdoutTask : null;
            string? stderr = stderrTask != null ? await stderrTask : null;

            _logger.Debug(
                "External tool '{ToolName}' completed with exit code {ExitCode}",
                tool.Name, process.ExitCode);

            return ExternalToolResult.Succeeded(process.ExitCode, stdout, stderr);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to execute external tool '{ToolName}'", tool.Name);
            return ExternalToolResult.Failed(ex.Message);
        }
    }

    public void AddTool(ExternalToolDefinition tool)
    {
        _settings.Tools.Add(tool);
        SaveToDisk();
        _toolsChangedSubject.OnNext(SystemUnit.Default);
        _logger.Information("Added external tool '{ToolName}'", tool.Name);
    }

    public void UpdateTool(ExternalToolDefinition tool)
    {
        int index = _settings.Tools.FindIndex(t => t.Id == tool.Id);
        if (index >= 0)
        {
            _settings.Tools[index] = tool;
            SaveToDisk();
            _toolsChangedSubject.OnNext(SystemUnit.Default);
            _logger.Information("Updated external tool '{ToolName}'", tool.Name);
        }
    }

    public void RemoveTool(string toolId)
    {
        ExternalToolDefinition? tool = _settings.Tools.FirstOrDefault(t => t.Id == toolId);
        if (tool != null)
        {
            _settings.Tools.Remove(tool);
            SaveToDisk();
            _toolsChangedSubject.OnNext(SystemUnit.Default);
            _logger.Information("Removed external tool '{ToolName}'", tool.Name);
        }
    }

    public void ReloadFromDisk()
    {
        try
        {
            _settings.Reload();
            _toolsChangedSubject.OnNext(SystemUnit.Default);
            _logger.Information("Reloaded {Count} external tool definitions from disk", _settings.Tools.Count);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to reload external tool settings from disk");
        }
    }

    public void SaveToDisk()
    {
        try
        {
            _settings.Save();
            _logger.Debug("Saved external tool settings to disk");
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to save external tool settings to disk");
        }
    }

    /// <summary>
    /// Substitutes variables in a string using the provided context.
    /// Supports P4V-compatible variable syntax:
    ///
    /// Selection variables (%):
    ///   %d/%D = Selected files/folders (depot syntax)
    ///   %f/%F = Selected files (workspace/local syntax)
    ///   %c/%C = Selected changelists
    ///   %p/%P = Selected pending changelists
    ///   %s/%S = Selected submitted changelists
    ///   %u    = Selected user
    ///   %%    = Literal %
    ///
    /// Current context variables ($):
    ///   $c = Current client/workspace
    ///   $p = Current port
    ///   $u = Current user
    ///   $r = Current client workspace root
    ///   $% = Literal %
    ///   $$ = Literal $
    /// </summary>
    public string SubstituteVariables(string input, ExternalToolExecutionContext context)
    {
        if (string.IsNullOrEmpty(input))
        {
            return input;
        }

        StringBuilder result = new(input.Length * 2);

        for (int i = 0; i < input.Length; i++)
        {
            char current = input[i];

            if (current == '%' && i + 1 < input.Length)
            {
                char next = input[i + 1];
                // P4V-compatible % variables (selection-based)
                string? replacement = next switch
                {
                    // %d/%D = depot files (P4V: "Selected files or folders, depot syntax")
                    'd' or 'D' => JoinPaths(context.DepotFiles),
                    // %f/%F = local files (P4V: "Selected files, workspace syntax")
                    'f' or 'F' => JoinPaths(context.LocalFiles),
                    // %c/%C = changelists (P4V: "Selected changelists")
                    'c' or 'C' => context.ChangelistNumber ?? string.Empty,
                    // %p/%P = pending changelists (same as %c for our purposes)
                    'p' or 'P' => context.ChangelistNumber ?? string.Empty,
                    // %s/%S = submitted changelists (same as %c for our purposes)
                    's' or 'S' => context.ChangelistNumber ?? string.Empty,
                    // %u = selected user
                    'u' => context.User ?? string.Empty,
                    // %r = revision (B4U extension, not in P4V)
                    'r' => context.Revision ?? string.Empty,
                    // %n = selection count (B4U extension)
                    'n' => context.DepotFiles.Count.ToString(),
                    // %% = literal %
                    '%' => "%",
                    _ => null
                };

                if (replacement != null)
                {
                    result.Append(replacement);
                    i++; // Skip the next character
                    continue;
                }
            }
            else if (current == '$' && i + 1 < input.Length)
            {
                char next = input[i + 1];
                // P4V-compatible $ variables (current context)
                string? replacement = next switch
                {
                    // $c = current client/workspace
                    'c' => context.Client ?? string.Empty,
                    // $p = current port
                    'p' => context.Port ?? string.Empty,
                    // $u = current user
                    'u' => context.User ?? string.Empty,
                    // $r = current client workspace root
                    'r' => context.LocalDirectory ?? string.Empty,
                    // $% = literal %
                    '%' => "%",
                    // $$ = literal $
                    '$' => "$",
                    _ => null
                };

                if (replacement != null)
                {
                    result.Append(replacement);
                    i++; // Skip the next character
                    continue;
                }
            }

            result.Append(current);
        }

        return result.ToString();
    }

    private static string JoinPaths(IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            return string.Empty;
        }

        // Quote paths that contain spaces
        IEnumerable<string> quotedPaths = paths.Select(p =>
            p.Contains(' ') ? $"\"{p}\"" : p);

        return string.Join(" ", quotedPaths);
    }

    private void SetupFileWatcher()
    {
        if (string.IsNullOrEmpty(_settings.FilePath))
        {
            return;
        }

        string? directory = Path.GetDirectoryName(_settings.FilePath);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            return;
        }

        try
        {
            _fileWatcher = new FileSystemWatcher(directory)
            {
                Filter = Path.GetFileName(_settings.FilePath),
                NotifyFilter = NotifyFilters.LastWrite
            };

            // Debounce file change events
            Observable.FromEventPattern<FileSystemEventHandler, FileSystemEventArgs>(
                    h => _fileWatcher.Changed += h,
                    h => _fileWatcher.Changed -= h)
                .Throttle(TimeSpan.FromSeconds(1))
                .ObserveOnSafe(global::ReactiveUI.RxSchedulers.MainThreadScheduler)
                .Subscribe(_ =>
                {
                    _logger.Debug("External tool settings file changed, reloading...");
                    ReloadFromDisk();
                });

            _fileWatcher.EnableRaisingEvents = true;
            _logger.Debug("File watcher enabled for external tool settings");
        }
        catch (Exception ex)
        {
            _logger.Warning(ex, "Failed to set up file watcher for external tool settings");
        }
    }

    public P4VImportResult ImportFromP4V(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return P4VImportResult.Failed("File path is required.");
        }

        if (!File.Exists(filePath))
        {
            return P4VImportResult.Failed($"File not found: {filePath}");
        }

        try
        {
            XDocument doc = XDocument.Load(filePath);
            XElement? root = doc.Element("CustomToolDefList");
            if (root == null)
            {
                return P4VImportResult.Failed("Invalid P4V custom tools file: missing CustomToolDefList element.");
            }

            List<ExternalToolDefinition> importedTools = new();
            List<string> warnings = new();

            foreach (XElement toolDef in root.Elements("CustomToolDef"))
            {
                try
                {
                    ExternalToolDefinition? tool = ParseP4VToolDefinition(toolDef, warnings);
                    if (tool != null)
                    {
                        importedTools.Add(tool);
                    }
                }
                catch (Exception ex)
                {
                    string toolName = toolDef.Element("Definition")?.Element("Name")?.Value ?? "Unknown";
                    warnings.Add($"Failed to parse tool '{toolName}': {ex.Message}");
                }
            }

            _logger.Information(
                "Imported {Count} tools from P4V custom tools file with {WarningCount} warnings",
                importedTools.Count, warnings.Count);

            return P4VImportResult.Succeeded(importedTools, warnings);
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to parse P4V custom tools file: {FilePath}", filePath);
            return P4VImportResult.Failed($"Failed to parse file: {ex.Message}");
        }
    }

    // TODO: Should be a utility and support per platform usage
    public string? GetDefaultP4VCustomToolsPath()
    {
        // On Windows: %USERPROFILE%\.p4qt\customtools.xml
        // On macOS/Linux: ~/.p4qt/customtools.xml
        string? userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (string.IsNullOrEmpty(userProfile))
        {
            return null;
        }

        string path = Path.Combine(userProfile, ".p4qt", "customtools.xml");
        return File.Exists(path) ? path : null;
    }

    public ExternalToolDefinition? GetSubmitOverrideTool()
    {
        if (string.IsNullOrWhiteSpace(_settings.SubmitOverrideToolId))
        {
            return null;
        }

        return _settings.Tools.FirstOrDefault(t =>
            t.Id == _settings.SubmitOverrideToolId && t.IsEnabled);
    }

    public void SetSubmitOverrideTool(string? toolId)
    {
        _settings.SubmitOverrideToolId = toolId;
        SaveToDisk();
        _toolsChangedSubject.OnNext(SystemUnit.Default);

        if (string.IsNullOrWhiteSpace(toolId))
        {
            _logger.Information("Cleared submit override tool");
        }
        else
        {
            ExternalToolDefinition? tool = _settings.Tools.FirstOrDefault(t => t.Id == toolId);
            _logger.Information("Set submit override tool to '{ToolName}'", tool?.Name ?? toolId);
        }
    }

    public void SetSubmitOverrideBehavior(ExternalToolOverrideBehavior behavior)
    {
        _settings.SubmitOverrideBehavior = behavior;
        SaveToDisk();
        _toolsChangedSubject.OnNext(SystemUnit.Default);
        _logger.Information("Set submit override behavior to {SubmitOverrideBehavior}", behavior);
    }

    public async Task<ExternalToolResult> ExecuteSubmitOverrideAsync(
        string changelistNumber,
        ExternalToolExecutionContext context)
    {
        ExternalToolDefinition? tool = GetSubmitOverrideTool();
        if (tool == null)
        {
            return ExternalToolResult.Failed("No submit override tool is configured.");
        }

        // Create a context with the changelist number populated
        ExternalToolExecutionContext submitContext = new()
        {
            ChangelistNumber = changelistNumber,
            DepotFiles = context.DepotFiles,
            LocalFiles = context.LocalFiles,
            DepotDirectory = context.DepotDirectory,
            LocalDirectory = context.LocalDirectory,
            User = context.User,
            Port = context.Port,
            Client = context.Client,
            Revision = context.Revision
        };

        _logger.Information(
            "Executing submit override tool '{ToolName}' for changelist {ChangelistNumber}",
            tool.Name, changelistNumber);

        return await ExecuteAsync(tool, submitContext);
    }

    private ExternalToolDefinition? ParseP4VToolDefinition(XElement toolDef, List<string> warnings)
    {
        XElement? definition = toolDef.Element("Definition");
        if (definition == null)
        {
            return null;
        }

        string name = definition.Element("Name")?.Value ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        string command = definition.Element("Command")?.Value ?? string.Empty;
        string arguments = definition.Element("Arguments")?.Value ?? string.Empty;
        string initDir = definition.Element("InitDir")?.Value ?? string.Empty;
        string identifier = toolDef.Element("Identifier")?.Value ?? Guid.NewGuid().ToString("N");
        bool addToContext = string.Equals(
            toolDef.Element("AddToContext")?.Value, "true", StringComparison.OrdinalIgnoreCase);

        // Convert P4V variable syntax to B4U syntax
        string convertedArgs = ConvertP4VVariables(arguments, name, warnings);
        string convertedInitDir = ConvertP4VVariables(initDir, name, warnings);

        return new ExternalToolDefinition
        {
            Id = identifier,
            Name = name,
            Application = command,
            Arguments = convertedArgs,
            InitialDirectory = convertedInitDir,
            AddToToolsMenu = true,
            AddToContextMenu = addToContext,
            ContextMenuPlacement = addToContext ? ExternalToolContext.All : ExternalToolContext.None,
            IsEnabled = true,
            RunInBackground = false, // P4V tools typically show console
            IconKey = "mdi-console"
        };
    }

    /// <summary>
    /// Validates P4V variables and warns about unsupported ones.
    /// Since B4U now uses P4V-compatible syntax, most variables pass through unchanged.
    /// </summary>
    private static string ConvertP4VVariables(string input, string toolName, List<string> warnings)
    {
        if (string.IsNullOrEmpty(input))
        {
            return input;
        }

        // Check for unsupported P4V variables and warn
        for (int i = 0; i < input.Length; i++)
        {
            char current = input[i];

            if (current == '%' && i + 1 < input.Length)
            {
                char next = input[i + 1];
                // Unsupported P4V % variables: %a (label), %b (branch), %i (workspace specs),
                // %j/%J (jobs), %o/%O (checked out files), %t (stream)
                if (char.ToLower(next) is 'a' or 'b' or 'i' or 'j' or 'o' or 't')
                {
                    warnings.Add($"Tool '{toolName}': Variable '%{next}' is not supported in B4U.");
                }
            }
            else if (current == '$' && i + 1 < input.Length)
            {
                char next = input[i + 1];
                // Unsupported P4V $ variable: $D (prompt dialog)
                if (next == 'D')
                {
                    warnings.Add($"Tool '{toolName}': Variable '$D' (prompt dialog) is not supported in B4U.");
                }
            }
        }

        // Return input unchanged - B4U now uses P4V-compatible syntax
        return input;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _fileWatcher?.Dispose();
        _toolsChangedSubject.Dispose();
        _isDisposed = true;
    }
}
