namespace Hexalith.Projects.Integration.Tests;

using Hexalith.Projects.PackageFixtures;
using Shouldly;
using Xunit;

/// <summary>Distinguishes a retained assertion result from failure to release the preceding runtime.</summary>
public sealed class PackagePhaseSequenceTests
{
    /// <summary>The next allocation follows successful disposal while the original assertion remains red.</summary>
    [Fact]
    public async Task DisposedAssertionFailureContinuesAndIsRetained()
    {
        List<string> events = [];
        IReadOnlyList<string> failures = await PackagePhaseSequence.RunAsync(new[] { 1, 2 }, async phase =>
        {
            events.Add("allocate:" + phase);
            await using var cleanup = new ControlledCleanup(events, phase, fail: false).ConfigureAwait(true);
            await Task.Yield();
            return phase == 1 ? "main:AssertionFailure" : null;
        }, TestContext.Current.CancellationToken);
        failures.ShouldBe(["main:AssertionFailure"]);
        events.ShouldBe(["allocate:1", "cleanup:1", "allocate:2", "cleanup:2"]);
    }

    /// <summary>A failed disposal prevents a phase from returning its assertion result or allocating a later runtime.</summary>
    [Fact]
    public async Task CleanupFailureHaltsLaterAllocation()
    {
        List<string> events = [];
        IOException failure = await Should.ThrowAsync<IOException>(() => PackagePhaseSequence.RunAsync(new[] { 1, 2 }, async phase =>
        {
            events.Add("allocate:" + phase);
            await using var cleanup = new ControlledCleanup(events, phase, fail: true).ConfigureAwait(true);
            await Task.Yield();
            return "main:AssertionFailure";
        }, TestContext.Current.CancellationToken));
        failure.Message.ShouldBe("owned cleanup failed");
        events.ShouldBe(["allocate:1", "cleanup:1"]);
    }

    /// <summary>A shutdown waits for disposal and never starts the next fixture phase.</summary>
    [Fact]
    public async Task CancellationDisposesCurrentPhaseWithoutAllocatingTheNext()
    {
        List<string> events = [];
        using CancellationTokenSource shutdown = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        TaskCompletionSource cleanupStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource releaseCleanup = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<IReadOnlyList<string>> run = PackagePhaseSequence.RunAsync(new[] { 1, 2 }, async phase =>
        {
            events.Add("allocate:" + phase);
            try
            {
                shutdown.Cancel();
                shutdown.Token.ThrowIfCancellationRequested();
                return null;
            }
            finally
            {
                cleanupStarted.SetResult();
                await releaseCleanup.Task.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
                events.Add("cleanup:" + phase);
            }
        }, shutdown.Token);
        await cleanupStarted.Task.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        try
        {
            run.IsCompleted.ShouldBeFalse();
            events.ShouldBe(["allocate:1"]);
        }
        finally
        {
            releaseCleanup.SetResult();
        }
        await Should.ThrowAsync<OperationCanceledException>(() => run);
        events.ShouldBe(["allocate:1", "cleanup:1"]);
    }

    /// <summary>Shutdown immediately after the final phase cannot report a successful run.</summary>
    [Fact]
    public async Task CancellationAfterTheFinalPhaseIsNotReportedAsSuccess()
    {
        using CancellationTokenSource shutdown = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await Should.ThrowAsync<OperationCanceledException>(() => PackagePhaseSequence.RunAsync(new[] { 1 }, async _ =>
        {
            await shutdown.CancelAsync().ConfigureAwait(true);
            return null;
        }, shutdown.Token));
    }

    private sealed class ControlledCleanup(List<string> events, int phase, bool fail) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            events.Add("cleanup:" + phase);
            return fail ? ValueTask.FromException(new IOException("owned cleanup failed")) : ValueTask.CompletedTask;
        }
    }
}
