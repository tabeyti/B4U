using B4U.Models;
using B4U.Services.Base;
using B4U.ViewModels;
using System.Reactive.Threading.Tasks;

namespace B4U.Tests;

public sealed class GoToSpecViewModelTests
{
    [Fact]
    public void Open_DefaultsToChangelistAndClearsInput()
    {
        var viewModel = new GoToSpecViewModel(new RecordingGoToSpecService())
        {
            SpecText = "123",
            SelectedIndex = 2
        };

        viewModel.Open();

        Assert.True(viewModel.IsOpen);
        Assert.Equal(0, viewModel.SelectedIndex);
        Assert.Equal(GoToSpecTargetKind.Changelist, viewModel.SelectedTarget.Kind);
        Assert.Equal(string.Empty, viewModel.SpecText);
    }

    [Fact]
    public void SelectNextAndPrevious_WrapTargets()
    {
        var viewModel = new GoToSpecViewModel(new RecordingGoToSpecService());
        viewModel.Open();

        viewModel.SelectPrevious();
        Assert.Equal(GoToSpecTargetKind.Stream, viewModel.SelectedTarget.Kind);

        viewModel.SelectNext();
        Assert.Equal(GoToSpecTargetKind.Changelist, viewModel.SelectedTarget.Kind);
    }

    [Fact]
    public async Task Confirm_RoutesSelectedTargetAndCloses()
    {
        var service = new RecordingGoToSpecService();
        var viewModel = new GoToSpecViewModel(service);

        viewModel.Open();
        viewModel.SelectNext();
        viewModel.SpecText = "rel-main";
        await viewModel.ConfirmCommand.Execute().ToTask();

        Assert.False(viewModel.IsOpen);
        Assert.Equal(GoToSpecTargetKind.Branch, service.TargetKind);
        Assert.Equal("rel-main", service.SpecName);
    }

    [Fact]
    public void Cancel_ClosesWithoutRouting()
    {
        var service = new RecordingGoToSpecService();
        var viewModel = new GoToSpecViewModel(service);

        viewModel.Open();
        viewModel.CancelCommand.Execute().Subscribe();

        Assert.False(viewModel.IsOpen);
        Assert.Null(service.SpecName);
    }

    private sealed class RecordingGoToSpecService : IGoToSpecService
    {
        public GoToSpecTargetKind? TargetKind { get; private set; }
        public string? SpecName { get; private set; }

        public Task GoToSpecAsync(GoToSpecTargetKind targetKind, string specName)
        {
            TargetKind = targetKind;
            SpecName = specName;
            return Task.CompletedTask;
        }
    }
}
