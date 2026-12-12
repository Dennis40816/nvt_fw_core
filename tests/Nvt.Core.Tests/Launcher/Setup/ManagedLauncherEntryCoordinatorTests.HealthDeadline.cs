// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Setup;
using Nvt.Core.Launcher.Transport;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Setup;

public sealed partial class ManagedLauncherEntryCoordinatorTests
{
    /// <summary>Progress appears once while a slow root read can still launch or report a typed failure.</summary>
    [Theory]
    [InlineData(ManagedInstallationRootStatus.Present, ManagedLauncherEntryOutcome.LaunchInstalled)]
    [InlineData(ManagedInstallationRootStatus.Unavailable, ManagedLauncherEntryOutcome.HealthUnavailable)]
    public async Task SlowHealthObservationShowsProgressAndPreservesResult(
        ManagedInstallationRootStatus status, ManagedLauncherEntryOutcome expected)
    {
        string root = Root("slow-health");
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var roots = new PendingRootProbe();
        using var handoff = new RecordingBootstrapHandoff(ImmutableBootstrapCompletionOutcome.Ready)
        {
            StartAction = () => time.Advance(TimeSpan.FromSeconds(4)),
        };
        ManagedLauncherEntryCoordinator coordinator = Create(
            root, new EntryStateStore(BoundState(root)), roots, handoff, timeProvider: time);

        int hints = 0;
        Task<ManagedLauncherEntryResult> running = coordinator.RunAsync(
            () => hints++, TestContext.Current.CancellationToken).AsTask();
        await roots.Entered.WaitAsync(TestContext.Current.CancellationToken);
        time.Advance(TimeSpan.FromMilliseconds(249));
        Assert.Equal(0, hints);
        time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(1, hints);
        time.Advance(TimeSpan.FromMinutes(1));
        Assert.False(running.IsCompleted);
        Assert.Equal(1, hints);
        Assert.Equal(0, handoff.StartCount);

        roots.Complete(status);
        ManagedLauncherEntryResult result = await running.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(expected == ManagedLauncherEntryOutcome.LaunchInstalled ? 1 : 0, handoff.StartCount);
    }

    /// <summary>Closing the hint cancels the wait even when the underlying read ignores cancellation.</summary>
    [Fact]
    public async Task InFlightCallerCancellationIsNotConvertedIntoHealthFailure()
    {
        string root = Root("in-flight-cancel");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var roots = new PendingRootProbe();
        using var handoff = new RecordingBootstrapHandoff(ImmutableBootstrapCompletionOutcome.Ready);
        ManagedLauncherEntryCoordinator coordinator = Create(
            root, new EntryStateStore(BoundState(root)), roots, handoff, timeProvider: time);

        Task<ManagedLauncherEntryResult> running = coordinator.RunAsync(cancellation.Cancel, cancellation.Token).AsTask();
        await roots.Entered.WaitAsync(TestContext.Current.CancellationToken);
        time.Advance(ManagedLauncherEntryCoordinator.ProgressDelay);

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => running.WaitAsync(TestContext.Current.CancellationToken));
        roots.Complete(ManagedInstallationRootStatus.Present);
        await roots.Returned.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, handoff.StartCount);
    }

    /// <summary>A failed progress callback is diagnostic only and cannot change the entry decision.</summary>
    [Fact]
    public async Task ThrowingProgressObserverCannotFailEntry()
    {
        string root = Root("progress-diagnostics");
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var failure = new InvalidOperationException("Progress window closed.");
        Exception? observed = null;
        using var handoff = new RecordingBootstrapHandoff(ImmutableBootstrapCompletionOutcome.Ready);
        ManagedLauncherEntryCoordinator coordinator = Create(
            root, new EntryStateStore(BoundState(root)), new AdvancingRootProbe(time, TimeSpan.FromSeconds(1)),
            handoff, timeProvider: time, observerDiagnostics: exception => observed = exception);

        ManagedLauncherEntryResult result = await coordinator.RunAsync(
            () => throw failure, TestContext.Current.CancellationToken);

        Assert.Same(failure, observed);
        Assert.Equal(ManagedLauncherEntryOutcome.LaunchInstalled, result.Outcome);
    }

    /// <summary>Late read failures reach diagnostics even when the observer itself throws.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AbandonedReadDiagnosticsCannotChangeEntryResult(bool throwFromDiagnostics)
    {
        string root = Root("abandoned-read-diagnostics");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var roots = new PendingRootProbe();
        var observed = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        Action<Exception> diagnostics = exception =>
        {
            observed.SetResult(exception);
            if (throwFromDiagnostics)
            {
                throw new IOException("Diagnostics failure.");
            }
        };
        using var handoff = new RecordingBootstrapHandoff(ImmutableBootstrapCompletionOutcome.Ready);
        ManagedLauncherEntryCoordinator coordinator = Create(
            root, new EntryStateStore(BoundState(root)), roots, handoff, observerDiagnostics: diagnostics);
        Task<ManagedLauncherEntryResult> running = coordinator.RunAsync(cancellation.Token).AsTask();
        await roots.Entered.WaitAsync(TestContext.Current.CancellationToken);
        Cancel(cancellation);
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => running.WaitAsync(TestContext.Current.CancellationToken));
        var failure = new IOException("Abandoned read failure.");

        roots.Fail(failure);
        Exception actual = await observed.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Same(failure, actual);
        Assert.True(running.IsCanceled);
        Assert.Equal(0, handoff.StartCount);
    }

    private sealed class PendingRootProbe : IManagedInstallationRootProbe
    {
        private readonly TaskCompletionSource<ManagedInstallationRootObservation> _pending =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _entered =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _returned =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        internal Task Entered => _entered.Task;
        internal Task Returned => _returned.Task;

        internal void Fail(Exception exception) => _pending.SetException(exception);

        internal void Complete(ManagedInstallationRootStatus status)
        {
            _ = _pending.TrySetResult(new(status));
        }

        public async ValueTask<ManagedInstallationRootObservation> ObserveAsync(
            string managedRoot,
            CancellationToken cancellationToken)
        {
            _ = _entered.TrySetResult();
            try
            {
                return await _pending.Task.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            }
            finally
            {
                _ = _returned.TrySetResult();
            }
        }
    }
}
