using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Enumeration;
using System.Text;
using B4U.Seeding.Configuration;

namespace B4U.Seeding.Services;

internal sealed class GitRepositoryInspector
{
    private readonly SeedSettings _settings;

    public GitRepositoryInspector(SeedSettings settings)
    {
        _settings = settings;
    }

    public async Task<string> ResolveCommitAsync(string revision, CancellationToken cancellationToken = default)
    {
        string output = await RunTextAsync(["rev-parse", $"{revision}^{{commit}}"], cancellationToken).ConfigureAwait(false);
        return output.Trim();
    }

    public async Task EnsureTagOrderAsync(CancellationToken cancellationToken = default)
    {
        GitCommitMetadata lowerMetadata = await GetCommitMetadataAsync(_settings.GitSource.LowerTag, cancellationToken).ConfigureAwait(false);
        GitCommitMetadata upperMetadata = await GetCommitMetadataAsync(_settings.GitSource.UpperTag, cancellationToken).ConfigureAwait(false);
        if (lowerMetadata.AuthoredAtUtc >= upperMetadata.AuthoredAtUtc)
        {
            throw new InvalidOperationException($"Lower tag '{_settings.GitSource.LowerTag}' must be older than '{_settings.GitSource.UpperTag}'.");
        }
    }

    public async Task<IReadOnlyList<string>> GetReplayCandidatesAsync(CancellationToken cancellationToken = default)
    {
        string lowerTagCommit = await ResolveCommitAsync(_settings.GitSource.LowerTag, cancellationToken).ConfigureAwait(false);
        string output = await RunTextAsync(
            ["rev-list", "--reverse", "--topo-order", "--no-merges", $"{_settings.GitSource.LowerTag}..{_settings.GitSource.UpperTag}"],
            cancellationToken).ConfigureAwait(false);
        string[] commits = output
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var results = new List<string>(commits.Length + 1) { lowerTagCommit };
        results.AddRange(commits);
        return results;
    }

    public async Task<GitCommitMetadata> GetCommitMetadataAsync(string commitSha, CancellationToken cancellationToken = default)
    {
        string format = "%H%x1f%an%x1f%ae%x1f%aI%x1f%s";
        string output = await RunTextAsync(["show", "--quiet", $"--format={format}", commitSha], cancellationToken).ConfigureAwait(false);
        string[] parts = output.Trim().Split('\x1f');
        if (parts.Length < 5)
        {
            throw new InvalidOperationException($"Unable to parse Git metadata for commit '{commitSha}'.");
        }

        return new GitCommitMetadata
        {
            CommitSha = parts[0],
            AuthorName = parts[1],
            AuthorEmail = parts[2],
            AuthoredAtUtc = DateTimeOffset.Parse(parts[3]).ToUniversalTime(),
            Subject = parts[4]
        };
    }

    public async Task<IReadOnlyList<GitChangedPath>> GetChangedPathsAsync(string commitSha, CancellationToken cancellationToken = default)
    {
        string output = await RunTextAsync(["diff-tree", "--root", "--no-commit-id", "--name-status", "-r", "--find-renames=90%", commitSha], cancellationToken).ConfigureAwait(false);
        return ParseChangedPaths(output);
    }

    public async Task<IReadOnlyList<GitChangedPath>> GetChangedPathsBetweenAsync(string fromRevision, string toRevision, CancellationToken cancellationToken = default)
    {
        string output = await RunTextAsync(["diff", "--name-status", "--find-renames=90%", fromRevision, toRevision], cancellationToken).ConfigureAwait(false);
        return ParseChangedPaths(output);
    }

    private IReadOnlyList<GitChangedPath> ParseChangedPaths(string output)
    {
        string[] lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var results = new List<GitChangedPath>(lines.Length);
        foreach (string line in lines)
        {
            string[] parts = line.Split('\t', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length < 2)
            {
                continue;
            }

            string status = parts[0];
            if (status.StartsWith('R') || status.StartsWith('C'))
            {
                if (parts.Length >= 3)
                {
                    TryAdd(results, new GitChangedPath(status[0], parts[1], parts[2]));
                }

                continue;
            }

            TryAdd(results, new GitChangedPath(status[0], null, parts[1]));
        }

        return results;
    }

    public async Task ExportArchiveAsync(string revision, string destinationRoot, CancellationToken cancellationToken = default)
    {
        string tempArchivePath = Path.Combine(Path.GetTempPath(), $"b4u-seed-{Guid.NewGuid():N}.tar");
        try
        {
            IReadOnlyList<string> includePaths = await GetExistingIncludePathsAsync(revision, cancellationToken).ConfigureAwait(false);
            await RunAsync(
                new[] { "archive", "--format=tar", $"--output={tempArchivePath}", revision }.Concat(includePaths),
                captureOutput: false,
                cancellationToken).ConfigureAwait(false);

            if (Directory.Exists(destinationRoot))
            {
                Directory.Delete(destinationRoot, recursive: true);
            }

            Directory.CreateDirectory(destinationRoot);
            TarFile.ExtractToDirectory(tempArchivePath, destinationRoot, overwriteFiles: true);
            RemoveExcludedPaths(destinationRoot);
        }
        finally
        {
            if (File.Exists(tempArchivePath))
            {
                File.Delete(tempArchivePath);
            }
        }
    }

    public async Task ExportChangedPathsAsync(
        string revision,
        string destinationRoot,
        IReadOnlyCollection<string> repoRelativePaths,
        CancellationToken cancellationToken = default)
    {
        if (repoRelativePaths.Count == 0)
        {
            return;
        }

        Directory.CreateDirectory(destinationRoot);

        foreach (string[] pathBatch in repoRelativePaths
                     .Where(path => !string.IsNullOrWhiteSpace(path) && IsIncluded(path))
                     .Distinct(StringComparer.OrdinalIgnoreCase)
                     .Chunk(200))
        {
            if (pathBatch.Length == 0)
            {
                continue;
            }

            string tempArchivePath = Path.Combine(Path.GetTempPath(), $"b4u-seed-{Guid.NewGuid():N}.tar");
            try
            {
                EnsureWritableTargets(destinationRoot, pathBatch);
                await RunAsync(
                    new[] { "archive", "--format=tar", $"--output={tempArchivePath}", revision }.Concat(pathBatch),
                    captureOutput: false,
                    cancellationToken).ConfigureAwait(false);

                TarFile.ExtractToDirectory(tempArchivePath, destinationRoot, overwriteFiles: true);
            }
            finally
            {
                if (File.Exists(tempArchivePath))
                {
                    File.Delete(tempArchivePath);
                }
            }
        }

        RemoveExcludedPaths(destinationRoot);
    }

    private static void EnsureWritableTargets(string destinationRoot, IReadOnlyList<string> repoRelativePaths)
    {
        foreach (string repoRelativePath in repoRelativePaths)
        {
            string localPath = Path.Combine(destinationRoot, repoRelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(localPath))
            {
                EnsureWritable(localPath);
            }
            else if (Directory.Exists(localPath))
            {
                EnsureDirectoryWritable(localPath);
            }
        }
    }

    public async Task WriteBlobAsync(string revision, string repoRelativePath, string destinationPath, CancellationToken cancellationToken = default)
    {
        string? directory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        EnsureWritable(destinationPath);
        await RunBinaryToFileAsync(["show", $"{revision}:{repoRelativePath}"], destinationPath, cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> GetTreeFileCountAsync(string revision, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> includePaths = await GetExistingIncludePathsAsync(revision, cancellationToken).ConfigureAwait(false);
        string output = await RunTextAsync(new[] { "ls-tree", "-r", "--name-only", revision }.Concat(includePaths).ToArray(), cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(output))
        {
            return 0;
        }

        int count = 0;
        foreach (string line in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (IsIncluded(line))
            {
                count++;
            }
        }

        return count;
    }

    public async Task<string?> FindFocusFileAsync(string revision, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> includePaths = await GetExistingIncludePathsAsync(revision, cancellationToken).ConfigureAwait(false);
        string output = await RunTextAsync(new[] { "ls-tree", "-r", "--name-only", revision }.Concat(includePaths).ToArray(), cancellationToken).ConfigureAwait(false);
        foreach (string line in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (IsIncluded(line) && IsLikelyTextFile(line))
            {
                return line.Replace('\\', '/');
            }
        }

        return null;
    }

    private void TryAdd(List<GitChangedPath> results, GitChangedPath path)
    {
        if (IsIncluded(path.NewPath))
        {
            results.Add(path);
            return;
        }

        if (!string.IsNullOrWhiteSpace(path.OldPath) && IsIncluded(path.OldPath))
        {
            results.Add(path);
        }
    }

    private bool IsIncluded(string path)
    {
        string normalizedPath = path.Replace('\\', '/');
        bool included = _settings.GitSource.IncludePaths.Count == 0 ||
                        _settings.GitSource.IncludePaths.Any(includePath =>
                            normalizedPath.Equals(includePath, StringComparison.OrdinalIgnoreCase) ||
                            normalizedPath.StartsWith($"{includePath.TrimEnd('/')}/", StringComparison.OrdinalIgnoreCase));

        if (!included)
        {
            return false;
        }

        return !_settings.GitSource.ExcludeGlobs.Any(pattern =>
            FileSystemName.MatchesSimpleExpression(pattern.Replace('\\', '/'), normalizedPath, ignoreCase: true));
    }

    private async Task<IReadOnlyList<string>> GetExistingIncludePathsAsync(string revision, CancellationToken cancellationToken)
    {
        if (_settings.GitSource.IncludePaths.Count == 0)
        {
            return [];
        }

        var includePaths = new List<string>(_settings.GitSource.IncludePaths.Count);
        foreach (string includePath in _settings.GitSource.IncludePaths)
        {
            string output = await RunTextAsync(["ls-tree", "--name-only", revision, includePath], cancellationToken).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(output))
            {
                includePaths.Add(includePath);
            }
        }

        if (includePaths.Count == 0)
        {
            throw new InvalidOperationException($"None of the configured include paths exist at revision '{revision}'.");
        }

        return includePaths;
    }

    private static bool IsLikelyTextFile(string path)
    {
        string extension = Path.GetExtension(path);
        return extension.Equals(".cs", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".cpp", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".h", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".ini", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".txt", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".md", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".uproject", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".uplugin", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".xml", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".json", StringComparison.OrdinalIgnoreCase);
    }

    private static void EnsureWritable(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        FileAttributes attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.ReadOnly) != 0)
        {
            File.SetAttributes(path, attributes & ~FileAttributes.ReadOnly);
        }
    }

    private static void EnsureDirectoryWritable(string rootPath)
    {
        foreach (string filePath in Directory.EnumerateFiles(rootPath, "*", SearchOption.AllDirectories))
        {
            EnsureWritable(filePath);
        }
    }

    private void RemoveExcludedPaths(string destinationRoot)
    {
        foreach (string filePath in Directory.EnumerateFiles(destinationRoot, "*", SearchOption.AllDirectories))
        {
            string relativePath = Path.GetRelativePath(destinationRoot, filePath).Replace('\\', '/');
            if (_settings.GitSource.ExcludeGlobs.Any(pattern =>
                FileSystemName.MatchesSimpleExpression(pattern.Replace('\\', '/'), relativePath, ignoreCase: true)))
            {
                File.Delete(filePath);
            }
        }

        DeleteEmptyDirectories(destinationRoot);
    }

    private static void DeleteEmptyDirectories(string rootPath)
    {
        foreach (string directoryPath in Directory.EnumerateDirectories(rootPath, "*", SearchOption.AllDirectories).OrderByDescending(path => path.Length))
        {
            if (!Directory.EnumerateFileSystemEntries(directoryPath).Any())
            {
                Directory.Delete(directoryPath, recursive: false);
            }
        }
    }

    private async Task<string> RunTextAsync(IEnumerable<string> arguments, CancellationToken cancellationToken)
    {
        ProcessResult result = await RunAsync(arguments, captureOutput: true, cancellationToken).ConfigureAwait(false);
        return result.StandardOutput;
    }

    private async Task RunBinaryToFileAsync(IEnumerable<string> arguments, string destinationPath, CancellationToken cancellationToken)
    {
        using var process = CreateProcess(arguments);
        process.Start();

        await using FileStream outputStream = File.Create(destinationPath);
        Task copyTask = process.StandardOutput.BaseStream.CopyToAsync(outputStream, cancellationToken);
        string error = await process.StandardError.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        await copyTask.ConfigureAwait(false);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Git command failed: git {string.Join(' ', arguments)}{Environment.NewLine}{error}");
        }
    }

    private async Task<ProcessResult> RunAsync(IEnumerable<string> arguments, bool captureOutput, CancellationToken cancellationToken)
    {
        using var process = CreateProcess(arguments);
        process.Start();

        string standardOutput = string.Empty;
        if (captureOutput)
        {
            standardOutput = await process.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        }

        string standardError = await process.StandardError.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Git command failed: git {string.Join(' ', arguments)}{Environment.NewLine}{standardError}");
        }

        return new ProcessResult(standardOutput, standardError);
    }

    private Process CreateProcess(IEnumerable<string> arguments)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = _settings.GitSource.RepositoryPath,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = false,
            UseShellExecute = false,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        startInfo.ArgumentList.Add("-c");
        startInfo.ArgumentList.Add($"safe.directory={_settings.GitSource.RepositoryPath.Replace('\\', '/')}");
        startInfo.ArgumentList.Add("-C");
        startInfo.ArgumentList.Add(_settings.GitSource.RepositoryPath);
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return new Process { StartInfo = startInfo };
    }

    private readonly record struct ProcessResult(string StandardOutput, string StandardError);
}

internal sealed class GitCommitMetadata
{
    public string CommitSha { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorEmail { get; set; } = string.Empty;
    public DateTimeOffset AuthoredAtUtc { get; set; }
    public string Subject { get; set; } = string.Empty;
}

internal readonly record struct GitChangedPath(char Status, string? OldPath, string NewPath);
