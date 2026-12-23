// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
using Nvt.Core.Processes;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Processes;

public sealed partial class SystemExternalProcessRunnerLifetimeTests
{
    /// <summary>A run that returns before the child exits keeps the resource and the slot until the actual exit.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReleaseOnExitStaysHeldAfterTheRunReturnsUntilTheChildExits(bool cancel)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows process execution is required.");
        }

        using var workspace = TestWorkspace.Create();
        using var children = EndChildrenBeforeCleanup();
        var capacity = new ExternalProcessCapacity(1);
        var termination = new TerminationSeam();
        var phases = new PhaseRecorder();
        var exit = new ExitSeam();
        using var resource = new ReleaseRecorder(() => exit.ChildHasExited);
        SystemExternalProcessRunner runner = CreateReleaseRunner(termination.Ignore, phases, capacity, exit);
        using var cancellation = new CancellationTokenSource();
        try
        {
            TimeSpan timeout = cancel ? TimeSpan.FromSeconds(60) : TimeSpan.FromMilliseconds(300);
            Task<ExternalProcessResult> run = runner
                .RunAsync(QuietWait(workspace.RootPath, timeout), resource, cancellation.Token)
                .AsTask();
            if (cancel)
            {
                _ = await phases.ReachedAsync(ExternalProcessRunnerPhase.Started).WaitAsync(_watchdog, TestToken);
                _ = await CancelWithinAsync(cancellation, _cancelReturnBound);
                _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(_watchdog, TestToken));
            }
            else
            {
                Assert.True((await run.WaitAsync(_watchdog, TestToken)).TimedOut);
            }

            Assert.True(phases.HasReached(ExternalProcessRunnerPhase.Detached), "The child exit was not awaited.");
            Assert.False(exit.CanBeStopped, "The exit wait can be canceled while the child is alive.");
            Assert.Equal(0, resource.Releases);
            Assert.Equal(1, capacity.InUse);

            termination.KillCaptured();
            _ = await phases.ReachedAsync(ExternalProcessRunnerPhase.ResourcesReleased).WaitAsync(_watchdog, TestToken);

            Assert.Equal(1, resource.Releases);
            Assert.True(resource.ConditionAtRelease, "The resource was released before the child exited.");
            Assert.Equal(0, capacity.InUse);
        }
        finally
        {
            termination.KillCaptured();
        }
    }

    /// <summary>A natural exit is signaled only after the resource is released, and it is released once.</summary>
    [Fact]
    public async Task ReleaseOnExitPrecedesTheNaturalExitReport()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows process execution is required.");
        }

        using var workspace = TestWorkspace.Create();
        using var children = EndChildrenBeforeCleanup();
        var capacity = new ExternalProcessCapacity(1);
        var phases = new PhaseRecorder();
        var exit = new ExitSeam();
        using var resource = new ReleaseRecorder(
            () => exit.ChildHasExited && !phases.HasReached(ExternalProcessRunnerPhase.ExitSignaled));
        SystemExternalProcessRunner runner = CreateReleaseRunner(KillTree, phases, capacity, exit);

        ExternalProcessResult result = await runner.RunAsync(QuickExit(workspace.RootPath), resource, TestToken)
            .AsTask()
            .WaitAsync(_watchdog, TestToken);
        _ = await phases.ReachedAsync(ExternalProcessRunnerPhase.ResourcesReleased).WaitAsync(_watchdog, TestToken);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(ExternalProcessCleanup.Complete, result.Cleanup);
        Assert.True(resource.ConditionAtRelease, "The resource must be released after the exit and before its report.");
        Assert.Equal(1, resource.Releases);
        Assert.Equal(0, capacity.InUse);
    }

    /// <summary>A failed release is not reported as a normal exit and does not stop the other cleanup.</summary>
    [Fact]
    public async Task ReleaseOnExitFailureIsUnconfirmedAndKeepsTheOtherCleanup()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows process execution is required.");
        }

        using var workspace = TestWorkspace.Create();
        using var children = EndChildrenBeforeCleanup();
        var capacity = new ExternalProcessCapacity(1);
        var phases = new PhaseRecorder();
        using var resource = new ReleaseRecorder(static () => throw new IOException("Injected release failure."));
        SystemExternalProcessRunner runner = CreateReleaseRunner(KillTree, phases, capacity, new ExitSeam());

        ExternalProcessResult result = await runner.RunAsync(QuickExit(workspace.RootPath), resource, TestToken)
            .AsTask()
            .WaitAsync(_watchdog, TestToken);

        Assert.Equal(-1, result.ExitCode);
        Assert.False(result.TimedOut);
        Assert.Equal(ExternalProcessCleanup.TerminationUnconfirmed, result.Cleanup);

        // Published only when every handle of the invocation was disposed without error.
        _ = await phases.ReachedAsync(ExternalProcessRunnerPhase.ResourcesReleased).WaitAsync(_watchdog, TestToken);
        Assert.Equal(1, resource.Releases);
        Assert.Equal(0, capacity.InUse);
    }

    /// <summary>When no process starts, the runner releases the resource before the failure reaches the caller.</summary>
    [Theory]
    [InlineData("capacity", typeof(ExternalProcessCleanupCapacityException))]
    [InlineData("canceled", typeof(OperationCanceledException))]
    [InlineData("start", typeof(ExternalProcessStartFailedException))]
    public async Task ReleaseOnExitIsReleasedWhenNoProcessStarts(string refusal, Type expected)
    {
        using var workspace = TestWorkspace.Create();
        var capacity = new ExternalProcessCapacity(1);
        if (refusal == "capacity")
        {
            Assert.True(capacity.TryReserve(out _));
        }

        int inUse = capacity.InUse;
        using var resource = new ReleaseRecorder(static () => true);
        SystemExternalProcessRunner runner = CreateReleaseRunner(KillTree, new PhaseRecorder(), capacity, new ExitSeam());
        var missing = new ExternalProcessStartInfo(
            workspace.GetPath("missing.exe"), workspace.RootPath, [], TimeSpan.FromSeconds(HelperLifetimeSeconds));

        Exception? failure = await Record.ExceptionAsync(() => runner
            .RunAsync(missing, resource, new CancellationToken(canceled: refusal == "canceled"))
            .AsTask());

        Assert.IsType(expected, failure);
        Assert.Equal(1, resource.Releases);
        Assert.Equal(inUse, capacity.InUse);
    }

    /// <summary>A null argument is refused before the runner takes ownership of the resource.</summary>
    [Fact]
    public async Task ReleaseOnExitStaysWithTheCallerWhenAnArgumentIsNull()
    {
        using var workspace = TestWorkspace.Create();
        using var resource = new ReleaseRecorder(static () => true);
        var runner = new SystemExternalProcessRunner();

        _ = await Assert.ThrowsAsync<ArgumentNullException>(
            "startInfo", () => runner.RunAsync(null!, resource, TestToken).AsTask());
        _ = await Assert.ThrowsAsync<ArgumentNullException>(
            "releaseOnExit", () => runner.RunAsync(QuickExit(workspace.RootPath), null!, TestToken).AsTask());

        Assert.Equal(0, resource.Releases);
    }

    private SystemExternalProcessRunner CreateReleaseRunner(
        Action<Process> terminateTree,
        PhaseRecorder phases,
        ExternalProcessCapacity capacity,
        ExitSeam exit)
    {
        return new SystemExternalProcessRunner(ExternalProcessRunnerSeams.Production with
        {
            Timing = Fast,
            TerminateTree = terminateTree,
            Observe = phases.Record,
            Capacity = capacity,
            ObserveExit = Tracking(exit.ObserveAsync),
        });
    }

    /// <summary>Uses the production exit wait and records what the runner passed to it.</summary>
    private sealed class ExitSeam
    {
        // Guard: written before the wait starts and read only after the run or the release that follows it.
        private Process? _process;

        internal bool CanBeStopped { get; private set; }

        internal bool ChildHasExited => _process!.WaitForExit(0);

        internal Task ObserveAsync(Process process, CancellationToken stopObservation)
        {
            _process = process;
            CanBeStopped = stopObservation.CanBeCanceled;
            return ExternalProcessRunnerSeams.Production.ObserveExit(process, stopObservation);
        }
    }

    /// <summary>Counts releases and evaluates one condition at the moment of the release.</summary>
    private sealed class ReleaseRecorder(Func<bool> condition) : IDisposable
    {
        // Guard: Interlocked writes and Volatile reads.
        private int _releases;

        internal int Releases => Volatile.Read(ref _releases);

        // Guard: written by the single release and read after the runner published the final phase.
        internal bool ConditionAtRelease { get; private set; }

        public void Dispose()
        {
            // The test's own using disposes again after the assertions, so only the first call evaluates.
            if (Interlocked.Increment(ref _releases) == 1)
            {
                ConditionAtRelease = condition();
            }
        }
    }
}
