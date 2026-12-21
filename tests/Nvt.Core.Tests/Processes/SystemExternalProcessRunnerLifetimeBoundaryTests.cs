// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Processes;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Processes;

/// <summary>
/// Exercises admission boundaries while real exited processes retain unsettled reader custody. The child exits are real
/// events. Every cleanup wait uses a manual clock and the termination work item runs inline, so the result does not
/// depend on how fast the machine or the thread pool is.
/// </summary>
[Collection(ProcessSerialCollection.Name)]
public sealed class SystemExternalProcessRunnerLifetimeBoundaryTests
{
    private static readonly string[] _exitArguments = ["--mode", "exit"];
    private static readonly TimeSpan _watchdog = TimeSpan.FromSeconds(40);
    private static readonly ExternalProcessCleanupTiming _fast = new(
        TimeSpan.FromMilliseconds(1500), TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(500));

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    /// <summary>Below the limit another run is admitted; at the limit the next is refused until late readers settle.</summary>
    [Theory]
    [InlineData(1, "complete")]
    [InlineData(2, "complete")]
    [InlineData(3, "complete")]
    [InlineData(8, "complete")]
    [InlineData(1, "fault")]
    [InlineData(2, "fault")]
    [InlineData(3, "fault")]
    [InlineData(8, "fault")]
    [InlineData(1, "cancel")]
    [InlineData(2, "cancel")]
    [InlineData(3, "cancel")]
    [InlineData(8, "cancel")]
    public async Task DetachedReadersRetainExactCapacityUntilLateSettlement(int limit, string settlement)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows process execution is required.");
        }

        using var workspace = TestWorkspace.Create();
        var time = new ManualTimeProvider(ProcessTestClock.Start);
        var capacity = new ExternalProcessCapacity(limit);
        var invocations = new List<RetainedReaders>();
        var request = new ExternalProcessStartInfo(
            ProcessProbe.Executable, workspace.RootPath, _exitArguments, TimeSpan.FromSeconds(30));
        try
        {
            for (int count = 0; count < limit; count++)
            {
                Assert.Equal(count, capacity.InUse);
                var readers = new TaskCompletionSource<BoundedProcessOutput>(TaskCreationOptions.RunContinuationsAsynchronously);
                var detached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var runner = new SystemExternalProcessRunner(ExternalProcessRunnerSeams.Production with
                {
                    Timing = _fast,
                    Capacity = capacity,
                    Time = time,
                    // Inline, so the termination result is settled when the cleanup deadline is read.
                    ScheduleTermination = static termination => Task.FromResult(termination()),
                    // The real root exit is observed by the production seam; no live descendant needs termination.
                    TerminateTree = static _ => { },
                    Drain = (_, _) => readers.Task.WaitAsync(_watchdog, TestToken),
                    Observe = phase =>
                    {
                        if (phase == ExternalProcessRunnerPhase.Detached)
                        {
                            _ = detached.TrySetResult();
                        }
                        else if (phase == ExternalProcessRunnerPhase.ResourcesReleased)
                        {
                            _ = released.TrySetResult();
                        }
                    },
                });
                Task<ExternalProcessResult> run = runner.RunAsync(request, TestToken).AsTask();
                invocations.Add(new RetainedReaders(run, readers, detached.Task, released.Task));
                Assert.Equal(count + 1, capacity.InUse);
            }

            await AdvancePastCleanupDeadlineAsync(time, invocations);
            Assert.Equal(limit, capacity.InUse);

            var next = new SystemExternalProcessRunner(
                ExternalProcessRunnerSeams.Production with { Capacity = capacity, Time = time });
            await AssertRefusedAtCapacityAsync(next, request, limit);
            Assert.Equal(limit, capacity.InUse);

            await SettleAndAdmitNextAsync(capacity, next, request, invocations, settlement);
            Assert.Equal(0, capacity.InUse);
        }
        finally
        {
            await ReleaseAllAsync(invocations);
        }
    }

    /// <summary>
    /// Every run saw its child exit and now waits on a held-output timer of the manual clock. Move the clock past the
    /// whole cleanup deadline; no real time decides the outcome.
    /// </summary>
    /// <remarks>
    /// A fired timer resumes its run on the thread pool, so the run can read the clock while <c>Advance</c> is still
    /// firing the other timers and register its next timer only after <c>Advance</c> returned. That timer is then due
    /// past the deadline. Move the clock again until every run has returned.
    /// </remarks>
    private static async Task AdvancePastCleanupDeadlineAsync(ManualTimeProvider time, List<RetainedReaders> invocations)
    {
        await time.WhenPendingAsync(invocations.Count, _fast.Deadline, TestToken).WaitAsync(_watchdog, TestToken);
        time.Advance(_fast.Deadline);
        Task returned = Task.WhenAll(invocations.Select(static invocation => invocation.Run));
        while (!returned.IsCompleted)
        {
            Task late = time.WhenPendingAsync(1, _fast.Deadline, TestToken);
            _ = await Task.WhenAny(returned, late).WaitAsync(_watchdog, TestToken);
            if (!returned.IsCompleted)
            {
                time.Advance(_fast.Deadline);
            }
        }

        foreach (RetainedReaders invocation in invocations)
        {
            await AssertDetachedWithHeldOutputAsync(invocation);
        }
    }

    private static async Task AssertRefusedAtCapacityAsync(SystemExternalProcessRunner runner, ExternalProcessStartInfo request, int limit)
    {
        ExternalProcessCleanupCapacityException refused = await Assert.ThrowsAsync<ExternalProcessCleanupCapacityException>(
            () => runner.RunAsync(request, TestToken).AsTask().WaitAsync(_watchdog, TestToken));
        Assert.Equal(limit, refused.Limit);
        Assert.Equal(limit, refused.InUseInvocations);
    }

    private static async Task AssertDetachedWithHeldOutputAsync(RetainedReaders invocation)
    {
        ExternalProcessResult result = await invocation.Run.WaitAsync(_watchdog, TestToken);
        await invocation.Detached.WaitAsync(_watchdog, TestToken);
        Assert.Equal(0, result.ExitCode);
        Assert.False(result.TimedOut);
        Assert.Equal(ExternalProcessCleanup.OutputStreamHeldOpen, result.Cleanup);
        Assert.False(invocation.Released.IsCompleted);
    }

    private static async Task SettleAndAdmitNextAsync(
        ExternalProcessCapacity capacity,
        SystemExternalProcessRunner next,
        ExternalProcessStartInfo request,
        List<RetainedReaders> invocations,
        string settlement)
    {
        int limit = invocations.Count;
        RetainedReaders first = invocations[0];
        Settle(first.Readers, settlement);
        await first.Released.WaitAsync(_watchdog, TestToken);
        Assert.Equal(limit - 1, capacity.InUse);

        ExternalProcessResult accepted = await next.RunAsync(request, TestToken).AsTask().WaitAsync(_watchdog, TestToken);
        Assert.Equal(0, accepted.ExitCode);
        Assert.Equal(ExternalProcessCleanup.Complete, accepted.Cleanup);
        Assert.Equal(limit - 1, capacity.InUse);

        foreach (RetainedReaders invocation in invocations.Skip(1))
        {
            Settle(invocation.Readers, settlement);
            await invocation.Released.WaitAsync(_watchdog, TestToken);
        }
    }

    private static async Task ReleaseAllAsync(List<RetainedReaders> invocations)
    {
        foreach (RetainedReaders invocation in invocations)
        {
            _ = invocation.Readers.TrySetResult(new BoundedProcessOutput(string.Empty, true));
        }
        foreach (RetainedReaders invocation in invocations)
        {
            _ = await invocation.Run.WaitAsync(_watchdog, TestToken);
            await invocation.Released.WaitAsync(_watchdog, TestToken);
        }
    }

    private static void Settle(TaskCompletionSource<BoundedProcessOutput> readers, string settlement)
    {
        if (settlement == "fault")
        {
            readers.SetException(new IOException("late reader fault"));
        }
        else if (settlement == "cancel")
        {
            readers.SetCanceled(TestToken);
        }
        else
        {
            readers.SetResult(new BoundedProcessOutput(string.Empty, true));
        }
    }

    private sealed record RetainedReaders(
        Task<ExternalProcessResult> Run,
        TaskCompletionSource<BoundedProcessOutput> Readers,
        Task Detached,
        Task Released);
}
