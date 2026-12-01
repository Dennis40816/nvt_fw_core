// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Transport;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Transport;

/// <summary>Ports the pre-creation cancellation regressions from NFC's managed start fix.</summary>
public sealed class ManagedStartCancellationTests
{
    /// <summary>Caller cancellation waits for pre-creation lease release before allowing retry.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CallerCancellationBeforeCreationReleasesLeaseBeforeRethrowingAsync(bool workerThrowsCancellation)
    {
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var lease = new SemaphoreSlim(1, 1);
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new SignalWait("release managed start worker");
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var deadline = new ManagedStartDeadline(Timeout.InfiniteTimeSpan, time, caller.Token);
        Task<ManagedProcessStartResult> start = deadline.RunAsync<ManagedProcessStartResult>(async () =>
        {
            Assert.True(await lease.WaitAsync(0, TestContext.Current.CancellationToken));
            try
            {
                entered.SetResult();
                await release.WaitAsync(TestContext.Current.CancellationToken);
                Assert.False(deadline.TryBeginCreation());
                return workerThrowsCancellation
                    ? throw new OperationCanceledException(deadline.Token)
                    : new(ManagedProcessStartOutcome.ReadyTimeout, null);
            }
            finally
            {
                _ = lease.Release();
                exited.SetResult();
            }
        },
        static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null), caller.Token);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            await caller.CancelAsync();
            await WaitForCleanupAsync(start, time);
            Assert.False(await lease.WaitAsync(0, TestContext.Current.CancellationToken));
            _ = release.Set();

            await TransportFixture.AssertCancelledAsync(start);
            Assert.True(await lease.WaitAsync(0, TestContext.Current.CancellationToken));
            _ = lease.Release();
        }
        finally
        {
            _ = release.Set();
            await exited.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }
    }

    /// <summary>An uncooperative pre-creation worker cannot delay caller cancellation without a bound.</summary>
    [Fact]
    public async Task CallerCancellationBeforeCreationIsBoundedAndRefusesLateCreationAsync()
    {
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new SignalWait("release managed start worker");
        var creation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var deadline = new ManagedStartDeadline(Timeout.InfiniteTimeSpan, time, caller.Token);
        Task<ManagedProcessStartResult> start = deadline.RunAsync<ManagedProcessStartResult>(async () =>
        {
            entered.SetResult();
            await release.WaitAsync(TestContext.Current.CancellationToken);
            creation.SetResult(deadline.TryBeginCreation());
            return new(ManagedProcessStartOutcome.ReadyTimeout, null);
        },
        static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null), caller.Token);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            await caller.CancelAsync();
            await WaitForCleanupAsync(start, time);
            time.Advance(2 * ManagedProcessTermination.DefaultWaitTimeout);

            await TransportFixture.AssertCancelledAsync(start);
        }
        finally
        {
            _ = release.Set();
            Assert.False(await creation.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        }
    }

    /// <summary>N4 stays open when both five-second waits exhaust the terminal cleanup bound.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnfinishedCleanupAtBothWaitLimitsRemainsTerminationUnconfirmedAsync(bool callerCancellation)
    {
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var expiry = new CancellationTokenSource();
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new SignalWait("release managed start worker");
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var deadline = new ManagedStartDeadline(Timeout.InfiniteTimeSpan, time, caller.Token, expiry.Token);
        Task<ManagedProcessStartResult> start = deadline.RunAsync<ManagedProcessStartResult>(async () =>
        {
            try
            {
                Assert.True(deadline.TryBeginCreation());
                entered.SetResult();
                await release.WaitAsync(TestContext.Current.CancellationToken);
                return new(ManagedProcessStartOutcome.ReadyTimeout, null);
            }
            finally { exited.SetResult(); }
        },
        static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null), caller.Token);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            await (callerCancellation ? caller : expiry).CancelAsync();
            await WaitForCleanupAsync(start, time);
            time.Advance(ManagedProcessTermination.DefaultWaitTimeout);
            Assert.False(start.IsCompleted);
            time.Advance(ManagedProcessTermination.DefaultWaitTimeout);

            ManagedProcessStartResult result = await start.WaitAsync(
                TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.Equal(new ManagedProcessStartResult(ManagedProcessStartOutcome.TerminationUnconfirmed, null), result);
        }
        finally
        {
            _ = release.Set();
            await exited.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Confirmed cleanup before the bound preserves its outcome for either cancellation source.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmedCleanupBeforeLimitPreservesWorkerOutcomeAsync(bool callerCancellation)
    {
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        using var expiry = new CancellationTokenSource();
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new SignalWait("release managed start worker");
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var deadline = new ManagedStartDeadline(Timeout.InfiniteTimeSpan, time, caller.Token, expiry.Token);
        Task<ManagedProcessStartResult> start = deadline.RunAsync<ManagedProcessStartResult>(async () =>
        {
            try
            {
                Assert.True(deadline.TryBeginCreation());
                entered.SetResult();
                await release.WaitAsync(TestContext.Current.CancellationToken);
                return new(ManagedProcessStartOutcome.ReadyTimeout, null);
            }
            finally { exited.SetResult(); }
        },
        static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null), caller.Token);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            await (callerCancellation ? caller : expiry).CancelAsync();
            await WaitForCleanupAsync(start, time);
            time.Advance(ManagedProcessTermination.DefaultWaitTimeout);
            _ = release.Set();

            ManagedProcessStartResult result = await start.WaitAsync(
                TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.Equal(new ManagedProcessStartResult(ManagedProcessStartOutcome.ReadyTimeout, null), result);
        }
        finally
        {
            _ = release.Set();
            await exited.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }
    }

    private static async Task WaitForCleanupAsync(Task start, ManualTimeProvider time)
    {
        Task pending = time.WhenPendingAsync(1, 2 * ManagedProcessTermination.DefaultWaitTimeout,
            TestContext.Current.CancellationToken);
        _ = await Task.WhenAny(start, pending).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        Assert.False(start.IsCompleted);
        await pending.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }
}
