using B4U.ViewModels;

namespace B4U.Tests;

public sealed class ProgressQueueViewModelTests
{
    [Fact]
    public async Task EnqueueProgressItem_SeedsQueuedMetadataBeforeActivation()
    {
        var queue = new ProgressQueueViewModel();
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSecond = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        queue.EnqueueProgressItem(
            "first",
            async (_, progress) =>
            {
                firstStarted.TrySetResult();
                await releaseFirst.Task;
            },
            "First queued title",
            "First queued details");

        await firstStarted.Task;

        queue.EnqueueProgressItem(
            "second",
            async (_, progress) =>
            {
                await releaseSecond.Task;
            },
            "Second queued title",
            "Second queued details");

        ProgressViewModel queuedItem = await WaitUntilAsync(
            () => queue.QueuedItems.Count == 1 ? queue.QueuedItems[0] : null);

        Assert.Equal("Second queued title", queuedItem.Title);
        Assert.Equal("Second queued details", queuedItem.Details);
        Assert.True(queue.CanShowDetails);

        releaseFirst.TrySetResult();
        releaseSecond.TrySetResult();

        await WaitUntilAsync(() => !queue.CanShowDetails);
    }

    [Fact]
    public async Task EnqueueProgressItem_PromotesQueuedItemAfterActiveCompletes()
    {
        var queue = new ProgressQueueViewModel();
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseSecond = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        queue.EnqueueProgressItem(
            1,
            async (_, progress) =>
            {
                firstStarted.TrySetResult();
                await releaseFirst.Task;
            },
            "First item");

        await firstStarted.Task;

        queue.EnqueueProgressItem(
            2,
            async (_, progress) =>
            {
                secondStarted.TrySetResult();
                await releaseSecond.Task;
            },
            "Second item");

        releaseFirst.TrySetResult();
        await secondStarted.Task;

        ProgressViewModel activeItem = await WaitUntilAsync(
            () => queue.ActiveProgress?.Title == "Second item" ? queue.ActiveProgress : null);

        Assert.Equal("Second item", activeItem.Title);
        Assert.True(queue.HasActiveProgress);

        releaseSecond.TrySetResult();
        await WaitUntilAsync(() => !queue.HasActiveProgress);
    }

    private static async Task<T> WaitUntilAsync<T>(Func<T?> probe, int timeoutMs = 5000)
        where T : class
    {
        using var cancellation = new CancellationTokenSource(timeoutMs);

        while (!cancellation.IsCancellationRequested)
        {
            T? result = probe();
            if (result is not null)
            {
                return result;
            }

            await Task.Delay(25, cancellation.Token);
        }

        throw new TimeoutException("Timed out waiting for asynchronous queue state.");
    }

    private static async Task WaitUntilAsync(Func<bool> probe, int timeoutMs = 5000)
    {
        using var cancellation = new CancellationTokenSource(timeoutMs);

        while (!cancellation.IsCancellationRequested)
        {
            if (probe())
            {
                return;
            }

            await Task.Delay(25, cancellation.Token);
        }

        throw new TimeoutException("Timed out waiting for asynchronous queue state.");
    }
}
