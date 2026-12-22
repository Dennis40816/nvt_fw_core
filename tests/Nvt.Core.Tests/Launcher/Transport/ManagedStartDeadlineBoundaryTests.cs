// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Transport;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Transport;

/// <summary>Characterizes native timer bounds and deterministic cancellation around the creation boundary.</summary>
public sealed class ManagedStartDeadlineBoundaryTests
{
    /// <summary>The linked timer preserves the BCL inclusive maximum and its reserved infinite sentinel.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(4294967293)]
    [InlineData(4294967294)]
    public async Task TimerAcceptsExactBoundary(long milliseconds)
    {
        var deadline = new ManagedStartDeadline(TimeSpan.FromMilliseconds(milliseconds),
            TestContext.Current.CancellationToken);
        Assert.Equal(7, await deadline.RunAsync(
            static () => Task.FromResult(7), static () => -1, TestContext.Current.CancellationToken));
    }

    /// <summary>Values below the infinite sentinel or above the timer maximum are rejected.</summary>
    [Theory]
    [InlineData(-2)]
    [InlineData(4294967295)]
    public void TimerRejectsOutsideBoundary(long milliseconds)
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ManagedStartDeadline(TimeSpan.FromMilliseconds(milliseconds),
                TestContext.Current.CancellationToken));
    }

    /// <summary>Caller cancellation waits for pre-creation lease release before allowing retry.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task CallerCancellationBeforeCreationReleasesLeaseBeforeRethrowing(int workerEnding)
    {
        using CancellationTokenSource caller = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        using SemaphoreSlim lease = new(1, 1);
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ManagedStartDeadline deadline = new(Timeout.InfiniteTimeSpan, time, caller.Token);
        Task<ManagedProcessStartResult> start = deadline.RunAsync<ManagedProcessStartResult>(async () =>
        {
            Assert.True(await lease.WaitAsync(0, TestContext.Current.CancellationToken));
            try
            {
                entered.SetResult();
                await release.Task.WaitAsync(TestContext.Current.CancellationToken);
                Assert.False(deadline.TryBeginCreation());
                // 0 returns a result, 1 throws cancellation, 2 faults during cleanup.
                return workerEnding switch
                {
                    1 => throw new OperationCanceledException(deadline.Token),
                    2 => throw new IOException("Synthetic cleanup fault."),
                    _ => new(ManagedProcessStartOutcome.ReadyTimeout, null),
                };
            }
            finally
            {
                _ = lease.Release();
            }
        },
        static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null),
        caller.Token);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            await caller.CancelAsync();
            await time.WhenPendingAsync(1, 2 * ManagedProcessTermination.DefaultWaitTimeout, TestContext.Current.CancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
            Assert.False(start.IsCompleted);
            release.SetResult();

            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(
                async () => await start.WaitAsync(TestContext.Current.CancellationToken));
            Assert.True(await lease.WaitAsync(0, TestContext.Current.CancellationToken));
            _ = lease.Release();
        }
        finally
        {
            _ = release.TrySetResult();
        }
    }

    /// <summary>An uncooperative pre-creation worker cannot delay caller cancellation without a bound.</summary>
    [Fact]
    public async Task CallerCancellationBeforeCreationIsBoundedAndRefusesLateCreation()
    {
        using CancellationTokenSource caller = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource<bool> creation = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ManagedStartDeadline deadline = new(Timeout.InfiniteTimeSpan, time, caller.Token);
        Task<ManagedProcessStartResult> start = deadline.RunAsync<ManagedProcessStartResult>(async () =>
        {
            entered.SetResult();
            await release.Task.WaitAsync(TestContext.Current.CancellationToken);
            creation.SetResult(deadline.TryBeginCreation());
            return new(ManagedProcessStartOutcome.ReadyTimeout, null);
        },
        static () => new(ManagedProcessStartOutcome.TerminationUnconfirmed, null),
        caller.Token);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            await caller.CancelAsync();
            await time.WhenPendingAsync(1, 2 * ManagedProcessTermination.DefaultWaitTimeout, TestContext.Current.CancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
            time.Advance(2 * ManagedProcessTermination.DefaultWaitTimeout);

            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(
                async () => await start.WaitAsync(TestContext.Current.CancellationToken));
            release.SetResult();
            Assert.False(await creation.Task.WaitAsync(TestContext.Current.CancellationToken));
        }
        finally
        {
            _ = release.TrySetResult();
        }
    }

    /// <summary>An expired final gate cannot claim creation.</summary>
    [Fact]
    public async Task CancelledDeadlineCannotBeginCreation()
    {
        using var expiry = new CancellationTokenSource();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var deadline = new ManagedStartDeadline(TimeSpan.FromSeconds(10),
            TestContext.Current.CancellationToken, expiry.Token);
        Task<bool> result = deadline.RunAsync(async () =>
        {
            entered.SetResult();
            await release.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            return deadline.TryBeginCreation();
        }, static () => true, TestContext.Current.CancellationToken);
        try
        {
            await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
            await expiry.CancelAsync();
            release.SetResult();
            Assert.False(await result.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken));
        }
        finally { _ = release.TrySetResult(); }
    }
}
