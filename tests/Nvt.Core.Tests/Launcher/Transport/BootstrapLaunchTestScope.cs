// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics;
using System.IO.Pipes;
using Nvt.Core.Launcher.Transport;
using Nvt.Core.TestSupport;

namespace Nvt.Core.Tests.Launcher.Transport;

// Owns the launch until its background cleanup has released the workspace lease.
internal sealed class BootstrapLaunchTestScope : IAsyncDisposable
{
    private readonly ImmutableBootstrapProcessLaunch _launch;

    // Guard: callers serialize disposal, including an explicit expected cleanup failure.
    private bool _disposed;

    internal BootstrapLaunchTestScope(ImmutableBootstrapProcessLaunch launch) => _launch = launch;

    internal BootstrapLaunchTestScope(
        Task<Process?> startTask, AnonymousPipeServerStream pipe, BootstrapStartAuthorization gate,
        ManagedProcessLifetimeLease lifetime, IManagedProcessTermination termination,
        TimeProvider? observationClock = null)
    {
        // The observation runs on a manual clock, so it expires only when a test advances that clock.
        _launch = new(startTask, pipe, gate, lifetime, termination,
            ImmutableBootstrapProcessLaunch.MaximumCleanupObservationBudget,
            observationClock ?? new ManualTimeProvider(DateTimeOffset.UnixEpoch));
    }

    internal async ValueTask<ImmutableBootstrapAdmissionResult> WaitForAdmissionAsync(
        ImmutableBootstrapWaitBudget budget, CancellationToken cancellationToken)
    {
        Task<ImmutableBootstrapAdmissionResult> pending = _launch.WaitForAdmissionAsync(budget, cancellationToken).AsTask();
        await SignalWait.WaitAsync(pending, "bootstrap admission result", cancellationToken: Xunit.TestContext.Current.CancellationToken);
        return await pending;
    }

    internal async ValueTask<ImmutableBootstrapCompletionResult> WaitForCompletionAsync(
        ImmutableBootstrapWaitBudget budget, CancellationToken cancellationToken)
    {
        Task<ImmutableBootstrapCompletionResult> pending = _launch.WaitForCompletionAsync(budget, cancellationToken).AsTask();
        await SignalWait.WaitAsync(pending, "bootstrap completion result", cancellationToken: Xunit.TestContext.Current.CancellationToken);
        return await pending;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) { return; }
        _disposed = true;
        _launch.Dispose();
        await SignalWait.WaitAsync(_launch.WaitForCleanupAsync(), "bootstrap background cleanup and lease release");
    }
}
