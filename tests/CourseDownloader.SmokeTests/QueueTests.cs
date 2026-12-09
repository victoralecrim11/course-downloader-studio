using CourseDownloader.Core;

internal static class QueueTests
{
    public static async Task RunAsync(Action<bool, string> check)
    {
        var started = Enumerable.Range(0, 4).Select(_ => new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
        var finish = Enumerable.Range(0, 4).Select(_ => new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        async Task Work(int i, SemaphoreSlim? slots, CancellationToken ct)
        {
            if (slots != null) await slots.WaitAsync(ct);
            try { started[i].TrySetResult(true); await finish[i].Task.WaitAsync(ct); }
            finally { slots?.Release(); }
        }

        var queue = DownloadQueue.RunAsync(Enumerable.Range(0, 4), 2, Work, timeout.Token);
        await Task.WhenAll(started[0].Task, started[1].Task).WaitAsync(timeout.Token);
        check(!started[2].Task.IsCompleted && !started[3].Task.IsCompleted, "Queue respects limit");
        finish[0].SetResult(true);
        await started[2].Task.WaitAsync(timeout.Token);
        check(!finish[1].Task.IsCompleted, "Free slot starts next job without waiting for batch");
        foreach (var signal in finish) signal.TrySetResult(true);
        await queue;

        int count = 0;
        var allStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var unlimited = DownloadQueue.RunAsync(Enumerable.Range(0, 20), null, async (_, slots, ct) =>
        {
            if (slots != null) throw new Exception("Unexpected concurrency cap");
            if (Interlocked.Increment(ref count) == 20) allStarted.TrySetResult(true);
            await release.Task.WaitAsync(ct);
        }, timeout.Token);
        await allStarted.Task.WaitAsync(timeout.Token);
        check(count == 20, "Unlimited starts all twenty jobs");
        release.SetResult(true);
        await unlimited;

        using var gate = new DownloadJobGate();
        var attempt = gate.Begin(timeout.Token);
        gate.Pause();
        check(attempt.IsCancellationRequested && gate.IsPaused, "Pause cancels running attempt");
        gate.End();
        var waiting = gate.WaitAsync(timeout.Token);
        check(!waiting.IsCompleted, "Paused job waits");
        gate.Resume();
        await waiting;
        check(!gate.Begin(timeout.Token).IsCancellationRequested, "Resume creates new attempt");
        gate.End();
        gate.Pause();
        using var canceled = new CancellationTokenSource();
        var wait = gate.WaitAsync(canceled.Token);
        canceled.Cancel();
        try { await wait; check(false, "Global cancellation"); }
        catch (OperationCanceledException) { check(true, "Global cancellation releases paused wait"); }
        var data = DownloadTelemetry.Parse("Vid 12/24 50.5% 2.00MB/s 00:00:08");
        check(data?.Percent == 50.5 && data.BytesPerSecond == 2097152 && data.Eta == TimeSpan.FromSeconds(8), "Telemetry: progress, speed and ETA");
        check(DownloadTelemetry.Parse("INFO: no sample") is null, "Missing telemetry stays unknown");
        check(DownloadTelemetry.Parse("\u001b[32m100%\u001b[0m")?.Percent == 100, "ANSI progress parsing");
    }
}