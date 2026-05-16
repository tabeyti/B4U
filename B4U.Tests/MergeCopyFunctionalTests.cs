using Avalonia.Controls.Notifications;
using Avalonia.Headless.XUnit;
using B4U.Models;
using B4U.Perforce;
using B4U.Perforce.Models;
using B4U.Perforce.Parsing;
using B4U.Perforce.Records;
using B4U.Services;
using B4U.Services.Base;
using B4U.Services.Tools;
using B4U.ViewModels.Tools.MergeCopy;
using ReactiveUI;

namespace B4U.Tests;

[Trait("Category", "Functional")]
public sealed class MergeCopyFunctionalTests
{
    private const string EnvironmentPrefix = "B4U_MERGECOPY_TEST";

    [Fact]
    public async Task BranchListSpecInterchangesAndPreview_RunAgainstLiveBranchSpec()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        IReadOnlyList<BranchRecord> branches = await service.BranchesAsync(maxResults: 20, cancellationToken: TestContext.Current.CancellationToken);
        BranchRecord? branch = branches.FirstOrDefault(record => !string.IsNullOrWhiteSpace(record.Branch));
        if (branch == null)
        {
            Console.WriteLine("SKIP: No branch specs were found in the live functional environment.");
            return;
        }

        BranchSpecRecord? spec = await service.GetBranchSpecAsync(branch.Branch, TestContext.Current.CancellationToken);
        Assert.NotNull(spec);
        Assert.Equal(branch.Branch, spec.Branch);
        Assert.NotEmpty(spec.ViewMappings);
        Assert.All(spec.ViewMappings, mapping =>
        {
            Assert.False(string.IsNullOrWhiteSpace(mapping.LeftPath));
            Assert.False(string.IsNullOrWhiteSpace(mapping.RightPath));
        });

        IReadOnlyList<InterchangeRecord> interchanges = await service.InterchangesAsync(
            branch.Branch,
            maxResults: 10,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.All(interchanges, interchange => Assert.False(string.IsNullOrWhiteSpace(interchange.Change)));

        IReadOnlyList<IntegratePreviewRecord> preview = await service.IntegratePreviewAsync(
            branch.Branch,
            cancellationToken: TestContext.Current.CancellationToken);
        Assert.All(preview, record =>
        {
            Assert.False(string.IsNullOrWhiteSpace(record.DepotFile));
            Assert.False(string.IsNullOrWhiteSpace(record.Action));
        });
    }

    [AvaloniaFact]
    public async Task BranchDiffDocument_LoadsLiveBranchSummary()
    {
        if (!FunctionalTestEnvironment.TryLoad(EnvironmentPrefix, out FunctionalTestEnvironment? environment, out string? reason))
        {
            Console.WriteLine($"SKIP: {reason}");
            return;
        }

        PerforceService service = await environment!.CreateAdminServiceAsync();
        BranchService branchService = new(service, Serilog.Log.Logger);
        IReadOnlyList<BranchRecord> branches = await branchService.ListBranchesAsync(maxResults: 20, ct: TestContext.Current.CancellationToken);
        BranchRecord? branch = branches.FirstOrDefault(record => !string.IsNullOrWhiteSpace(record.Branch));
        if (branch == null)
        {
            Console.WriteLine("SKIP: No branch specs were found in the live functional environment.");
            return;
        }

        IReadOnlyList<BranchDiffEntry> entries = await branchService.GetBranchDiffSummaryAsync(
            branch.Branch,
            ct: TestContext.Current.CancellationToken);
        if (entries.Count == 0)
        {
            Console.WriteLine($"SKIP: Branch spec '{branch.Branch}' did not produce a diff2 summary.");
            return;
        }

        var document = new BranchDiffDocumentViewModel(
            Serilog.Log.Logger,
            branchService,
            service,
            new StubNotificationService(),
            new StubDiffCoordinatorService());

        await document.LoadAsync(branch.Branch);

        Assert.Equal(branch.Branch, document.BranchSpecName);
        Assert.Equal(entries.Count, document.TotalFiles);
        Assert.NotEmpty(document.Files);
        Assert.False(string.IsNullOrWhiteSpace(document.StatusSummary));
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

    private sealed class StubDiffCoordinatorService : IDiffCoordinatorService
    {
        public Task ShowDiffRequestAsync(DiffRequest request, bool usePreviewTab = false) => Task.CompletedTask;
        public Task DiffOpenedFileAgainstShelvedAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstWorkspaceAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstHaveRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffShelvedFileAgainstHeadRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowDiffAsync(FileDiff diff, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowExplicitDiffAsync(string leftSpec, string rightSpec, bool openInNewWindow = false) => Task.CompletedTask;
        public Task ShowWorkspaceDiffAgainstSpecAsync(string depotSpec, bool openInNewWindow = false) => Task.CompletedTask;
        public Task DiffAgainstLatestRevisionAsync(string depotFile, bool openInNewWindow = false) => Task.CompletedTask;
        public void InvalidateDiffsForFiles(IReadOnlyList<string> depotFiles) { }
    }
}
