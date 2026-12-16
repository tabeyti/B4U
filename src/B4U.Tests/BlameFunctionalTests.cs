using Avalonia.Controls.Notifications;
using Avalonia.Headless.XUnit;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Records;
using B4U.Services.Base;
using B4U.ViewModels.Tools;
using ReactiveUI;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class BlameFunctionalTests
{
    private const string EnvironmentPrefix = "B4U_BLAME_TEST";

    [Fact]
    public async Task AnnotateHeadRevision_ReturnsLiveLineMetadata()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string LocalPath, string DepotPath, FileLogRecord FileLog)? target =
            await TryFindAnnotatableFileAsync(service, minimumRevisions: 1, TestContext.Current.CancellationToken);
        if (target is null)
        {
            Console.WriteLine("SKIP: No synced tracked text file with submitted history was found under the current client root.");
            return;
        }

        BlameFile blame = await service.AnnotateAsync(
            BlameRequest.ForFileSpec(target.Value.DepotPath),
            TestContext.Current.CancellationToken);

        Assert.Equal(target.Value.DepotPath, blame.FileSpec);
        Assert.Equal(target.Value.DepotPath, blame.DepotFile);
        Assert.NotEmpty(blame.Lines);
        Assert.False(string.IsNullOrWhiteSpace(blame.Text));
        Assert.All(blame.Lines, line =>
        {
            Assert.True(line.LineNumber > 0);
            Assert.False(string.IsNullOrWhiteSpace(line.Change));
            Assert.False(string.IsNullOrWhiteSpace(line.User));
        });
        Assert.Contains(blame.Lines, line => target.Value.FileLog.Changes.Contains(ParseChange(line.Change)));
    }

    [Fact]
    public async Task AnnotateHistoricalRevision_ReturnsBoundedRevisionContent()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string LocalPath, string DepotPath, FileLogRecord FileLog)? target =
            await TryFindAnnotatableFileAsync(service, minimumRevisions: 2, TestContext.Current.CancellationToken);
        if (target is null)
        {
            Console.WriteLine("SKIP: No synced tracked text file with at least two submitted revisions was found under the current client root.");
            return;
        }

        int oldestIndex = target.Value.FileLog.Revisions.Count - 1;
        long historicalRevision = target.Value.FileLog.Revisions[oldestIndex];
        long historicalChange = target.Value.FileLog.Changes[oldestIndex];
        string revisionSpec = $"{target.Value.DepotPath}#{historicalRevision}";

        BlameFile blame = await service.AnnotateAsync(
            BlameRequest.ForFileSpec(revisionSpec),
            TestContext.Current.CancellationToken);

        Assert.Equal(revisionSpec, blame.FileSpec);
        Assert.Equal(target.Value.DepotPath, blame.DepotFile);
        Assert.NotEmpty(blame.Lines);
        Assert.All(blame.Lines, line =>
        {
            Assert.True(line.LineNumber > 0);
            Assert.False(string.IsNullOrWhiteSpace(line.Change));
            Assert.True(ParseChange(line.Change) <= historicalChange);
        });
        Assert.Contains(blame.Lines, line => ParseChange(line.Change) == historicalChange);
    }

    [AvaloniaFact]
    public async Task BlameTool_OpensLiveRequestAsSnapshotDocument()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        (string LocalPath, string DepotPath, FileLogRecord FileLog)? target =
            await TryFindAnnotatableFileAsync(service, minimumRevisions: 1, TestContext.Current.CancellationToken);
        if (target is null)
        {
            Console.WriteLine("SKIP: No synced tracked text file with submitted history was found under the current client root.");
            return;
        }

        var tool = new BlameToolViewModel(
            Serilog.Log.Logger,
            service,
            new StubClipboardService(),
            new StubNotificationService(),
            _ => Task.CompletedTask);

        await tool.OpenRequestAsSnapshotAsync(BlameRequest.ForFileSpec(target.Value.DepotPath));

        BlameDocumentViewModel activeDocument = Assert.IsType<BlameDocumentViewModel>(tool.ActiveDocument);
        Assert.False(activeDocument.IsLivePreview);
        Assert.Equal(target.Value.DepotPath, activeDocument.BlameFile.FileSpec);
        Assert.NotEmpty(activeDocument.BlameFile.Lines);
        Assert.Contains(activeDocument.BlameFile.Lines, line => target.Value.FileLog.Changes.Contains(ParseChange(line.Change)));
    }

    private static async Task<(string LocalPath, string DepotPath, FileLogRecord FileLog)?> TryFindAnnotatableFileAsync(
        PerforceService service,
        int minimumRevisions,
        CancellationToken cancellationToken)
    {
        string? clientRoot = await FunctionalTestEnvironment.ReadClientRootAsync(service).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(clientRoot) || !Directory.Exists(clientRoot))
        {
            return null;
        }

        foreach (string candidate in EnumerateCandidateFiles(clientRoot))
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<FStatRecord> records = await service.FstatAsync(candidate, cancellationToken).ConfigureAwait(false);
            FStatRecord? record = records.FirstOrDefault(IsCleanTrackedTextFile);
            if (record == null)
            {
                continue;
            }

            FileLogRecord? fileLog = await service.FileLogAsync(
                record.DepotFile,
                maxNumRevisions: Math.Max(minimumRevisions, 2),
                cancellationToken).ConfigureAwait(false);
            if (fileLog == null
                || fileLog.Revisions.Count < minimumRevisions
                || fileLog.Changes.Count < minimumRevisions)
            {
                continue;
            }

            BlameFile blame = await service.AnnotateAsync(
                BlameRequest.ForFileSpec(record.DepotFile),
                cancellationToken).ConfigureAwait(false);
            if (blame.Lines.Count == 0)
            {
                continue;
            }

            return (candidate, record.DepotFile, fileLog);
        }

        return null;
    }

    private static bool IsCleanTrackedTextFile(FStatRecord record) =>
        !string.IsNullOrWhiteSpace(record.DepotFile)
        && record.HaveRev > 0
        && string.IsNullOrWhiteSpace(record.Action)
        && (string.IsNullOrWhiteSpace(record.HeadType)
            || record.HeadType.StartsWith("text", StringComparison.OrdinalIgnoreCase)
            || record.HeadType.Contains("unicode", StringComparison.OrdinalIgnoreCase)
            || record.HeadType.Contains("utf", StringComparison.OrdinalIgnoreCase));

    private static long ParseChange(string change) =>
        long.TryParse(change, out long parsed) ? parsed : 0;

    private static IEnumerable<string> EnumerateCandidateFiles(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        int scannedDirectories = 0;

        while (pending.Count > 0 && scannedDirectories < 5000)
        {
            string directory = pending.Pop();
            scannedDirectories++;

            string directoryName = Path.GetFileName(directory);
            if (directoryName.StartsWith(".", StringComparison.Ordinal)
                || directoryName.StartsWith("b4u-", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(directory);
            }
            catch
            {
                continue;
            }

            foreach (string file in files)
            {
                string fileName = Path.GetFileName(file);
                if (fileName.StartsWith(".", StringComparison.Ordinal)
                    || fileName.EndsWith(".p4ignore", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                yield return file;
            }

            IEnumerable<string> directories;
            try
            {
                directories = Directory.EnumerateDirectories(directory);
            }
            catch
            {
                continue;
            }

            foreach (string child in directories)
            {
                pending.Push(child);
            }
        }
    }

    private sealed class StubClipboardService : IClipboardService
    {
        public Task<bool> SetTextAsync(string text) => Task.FromResult(true);
    }

    private sealed class StubNotificationService : INotificationService
    {
        public string Message { get; set; } = string.Empty;
        public Interaction<Notification, bool> NotifyInteraction { get; } = new();
        public Task NotifySuccess(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyInfo(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyWarning(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(string message, string? title = null) => Task.CompletedTask;
        public Task NotifyError(Exception ex, string? message = null, string? title = null) => Task.CompletedTask;
    }
}
