using B4U.ViewModels;

namespace B4U.Tests;

public sealed class ProgressViewModelTests
{
    [Fact]
    public async Task StandardProgress_ReportZeroPercent_DoesNotThrow()
    {
        await RunWithImmediateContext(async () =>
        {
            var viewModel = new ProgressViewModel();
            _ = viewModel.Start("Sync", "Scanning", indeterminate: false);

            await Task.Delay(1100);

            Exception? exception = Record.Exception(() => viewModel.StandardProgress.Report(0));
            Assert.Null(exception);
            Assert.Equal(0, viewModel.ProgressValue);
        });
    }

    [Fact]
    public async Task TransferProgress_ReportZeroBytesTransferred_DoesNotThrow()
    {
        await RunWithImmediateContext(async () =>
        {
            var viewModel = new ProgressViewModel();
            _ = viewModel.Start("Sync", "Transferring", indeterminate: false);

            await Task.Delay(750);

            Exception? exception = Record.Exception(() => viewModel.TransferProgress.Report((0, 1024)));
            Assert.Null(exception);
            Assert.Equal(0, viewModel.ProgressValue);
        });
    }

    [Fact]
    public async Task TransferProgress_ReportZeroTotalBytes_DoesNotThrow()
    {
        await RunWithImmediateContext(async () =>
        {
            var viewModel = new ProgressViewModel();
            _ = viewModel.Start("Sync", "Transferring", indeterminate: false);

            await Task.Delay(750);

            Exception? exception = Record.Exception(() => viewModel.TransferProgress.Report((128, 0)));
            Assert.Null(exception);
            Assert.Equal(0, viewModel.ProgressValue);
        });
    }

    private static async Task RunWithImmediateContext(Func<Task> action)
    {
        SynchronizationContext? original = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new ImmediateSynchronizationContext());

        try
        {
            await action();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(original);
        }
    }

    private sealed class ImmediateSynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
        {
            d(state);
        }
    }
}
