// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Persistence;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Coordination;

public sealed partial class LauncherBootstrapCoordinatorTests
{
    // Candidate READY, candidate failure, rollback READY, existing READY, existing failure.
    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(4, true)]
    public async Task FollowUpLoadExceptionReleasesWriter(int path, bool launcherLoad)
    {
        using var app = new CoordinationStateStore(FollowUpAppState(path));
        var launcherStore = new RecordingLauncherStateStore(FollowUpLauncherState(path));
        var process = FollowUpProcess(path, app);
        var failure = new InvalidOperationException("Injected consistent-state load failure.");
        Action failLoad = () =>
        {
            if (app.WriteLeaseCount == 2)
            {
                Assert.True(app.HoldsWriter);
                throw failure;
            }
        };
        SetFollowUpLoadHook(app, launcherStore, launcherLoad, failLoad);
        var coordinator = new LauncherBootstrapCoordinator(Root, app.StatePath, app, launcherStore,
            new TraceLauncherRepository(app, _launcher100, _launcher101), process);

        InvalidOperationException observed = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            coordinator.RunAsync(TestContext.Current.CancellationToken).AsTask());

        Assert.Same(failure, observed);
        Assert.Equal(2, app.WriteLeaseCount);
        Assert.Equal(FollowUpPhase(path), launcherStore.Current!.Pending!.Phase);
        await AssertWriterReleasedAsync(app);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    [InlineData(4, true)]
    public async Task FollowUpLoadCancellationReleasesWriter(int path, bool launcherLoad)
    {
        using var app = new CoordinationStateStore(FollowUpAppState(path));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var launcherStore = new RecordingLauncherStateStore(FollowUpLauncherState(path));
        var process = FollowUpProcess(path, app);
        int launcherLoadsAtCancel = -1;
        Action cancelLoad = () =>
        {
            if (app.WriteLeaseCount == 2)
            {
                Assert.True(app.HoldsWriter);
                launcherLoadsAtCancel = launcherStore.LoadCount;
                cancellation.Cancel();
            }
        };
        SetFollowUpLoadHook(app, launcherStore, launcherLoad, cancelLoad);
        var coordinator = new LauncherBootstrapCoordinator(Root, app.StatePath, app, launcherStore,
            new TraceLauncherRepository(app, _launcher100, _launcher101), process);

        OperationCanceledException observed = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            coordinator.RunAsync(cancellation.Token).AsTask());

        Assert.Equal(cancellation.Token, observed.CancellationToken);
        // The re-read itself observes the token: no launcher journal is read after the cancel.
        Assert.Equal(launcherLoadsAtCancel, launcherStore.LoadCount);
        Assert.Equal(2, app.WriteLeaseCount);
        Assert.Equal(FollowUpPhase(path), launcherStore.Current!.Pending!.Phase);
        await AssertWriterReleasedAsync(app);
    }

    [Theory]
    [InlineData(0, VersionManagerStateLoadIssue.Unavailable, LauncherBootstrapOutcome.StateUnavailable)]
    [InlineData(0, VersionManagerStateLoadIssue.Invalid, LauncherBootstrapOutcome.InvalidState)]
    [InlineData(0, VersionManagerStateLoadIssue.Missing, LauncherBootstrapOutcome.InvalidState)]
    [InlineData(1, VersionManagerStateLoadIssue.Unavailable, LauncherBootstrapOutcome.StateUnavailable)]
    [InlineData(1, VersionManagerStateLoadIssue.Invalid, LauncherBootstrapOutcome.InvalidState)]
    [InlineData(1, VersionManagerStateLoadIssue.Missing, LauncherBootstrapOutcome.InvalidState)]
    [InlineData(2, VersionManagerStateLoadIssue.Unavailable, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(2, VersionManagerStateLoadIssue.Invalid, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(2, VersionManagerStateLoadIssue.Missing, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(3, VersionManagerStateLoadIssue.Unavailable, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(3, VersionManagerStateLoadIssue.Invalid, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(3, VersionManagerStateLoadIssue.Missing, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(4, VersionManagerStateLoadIssue.Unavailable, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(4, VersionManagerStateLoadIssue.Invalid, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(4, VersionManagerStateLoadIssue.Missing, LauncherBootstrapOutcome.StateChanged)]
    public async Task FollowUpCallersKeepTheirLoadIssueMapping(
        int path, VersionManagerStateLoadIssue issue, LauncherBootstrapOutcome expected)
    {
        using var app = new CoordinationStateStore(FollowUpAppState(path));
        var launcherStore = new RecordingLauncherStateStore(FollowUpLauncherState(path));
        app.BeforeLoad = () =>
        {
            if (app.WriteLeaseCount == 2)
            {
                Assert.True(app.HoldsWriter);
                app.LoadIssue = issue;
            }
        };
        var coordinator = new LauncherBootstrapCoordinator(Root, app.StatePath, app, launcherStore,
            new TraceLauncherRepository(app, _launcher100, _launcher101), FollowUpProcess(path, app));

        LauncherBootstrapResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(path < 3 ? _launcher101 : _launcher100, result.FailedLauncher);
        Assert.Null(result.RunningLauncher);
        Assert.Equal(FollowUpPhase(path), launcherStore.Current!.Pending!.Phase);
        Assert.Equal(2, app.WriteLeaseCount);
        Assert.All(app.Waits, AssertStartupWriterLeaseTimeout);
        await AssertWriterReleasedAsync(app);
    }

    [Theory]
    [InlineData(0, LauncherBootstrapStateLoadIssue.Unavailable, LauncherBootstrapOutcome.StateUnavailable)]
    [InlineData(0, LauncherBootstrapStateLoadIssue.Invalid, LauncherBootstrapOutcome.InvalidState)]
    [InlineData(0, LauncherBootstrapStateLoadIssue.Missing, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(1, LauncherBootstrapStateLoadIssue.Unavailable, LauncherBootstrapOutcome.StateUnavailable)]
    [InlineData(1, LauncherBootstrapStateLoadIssue.Invalid, LauncherBootstrapOutcome.InvalidState)]
    [InlineData(1, LauncherBootstrapStateLoadIssue.Missing, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(2, LauncherBootstrapStateLoadIssue.Unavailable, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(2, LauncherBootstrapStateLoadIssue.Invalid, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(2, LauncherBootstrapStateLoadIssue.Missing, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(3, LauncherBootstrapStateLoadIssue.Unavailable, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(3, LauncherBootstrapStateLoadIssue.Invalid, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(3, LauncherBootstrapStateLoadIssue.Missing, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(4, LauncherBootstrapStateLoadIssue.Unavailable, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(4, LauncherBootstrapStateLoadIssue.Invalid, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(4, LauncherBootstrapStateLoadIssue.Missing, LauncherBootstrapOutcome.StateChanged)]
    public async Task FollowUpCallersKeepTheirLauncherLoadIssueMapping(
        int path, LauncherBootstrapStateLoadIssue issue, LauncherBootstrapOutcome expected)
    {
        using var app = new CoordinationStateStore(FollowUpAppState(path));
        var launcherStore = new RecordingLauncherStateStore(FollowUpLauncherState(path));
        launcherStore.BeforeLoad = () =>
        {
            if (app.WriteLeaseCount == 2)
            {
                Assert.True(app.HoldsWriter);
                launcherStore.LoadIssue = issue;
            }
        };
        var coordinator = new LauncherBootstrapCoordinator(Root, app.StatePath, app, launcherStore,
            new TraceLauncherRepository(app, _launcher100, _launcher101), FollowUpProcess(path, app));

        LauncherBootstrapResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(path < 3 ? _launcher101 : _launcher100, result.FailedLauncher);
        Assert.Equal(FollowUpPhase(path), launcherStore.Current!.Pending!.Phase);
        Assert.Equal(2, app.WriteLeaseCount);
        await AssertWriterReleasedAsync(app);
    }

    [Theory]
    [InlineData(0, false, LauncherBootstrapOutcome.ManagedRootMismatch)]
    [InlineData(0, true, LauncherBootstrapOutcome.AppMutationPending)]
    [InlineData(1, false, LauncherBootstrapOutcome.ManagedRootMismatch)]
    [InlineData(1, true, LauncherBootstrapOutcome.AppMutationPending)]
    [InlineData(2, false, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(2, true, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(3, false, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(3, true, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(4, false, LauncherBootstrapOutcome.StateChanged)]
    [InlineData(4, true, LauncherBootstrapOutcome.StateChanged)]
    public async Task FollowUpCallersKeepTheirConsistencyIssueMapping(
        int path, bool journalConflict, LauncherBootstrapOutcome expected)
    {
        using var app = new CoordinationStateStore(FollowUpAppState(path));
        var launcherStore = new RecordingLauncherStateStore(FollowUpLauncherState(path))
        {
            StateAfterFirstLoad = journalConflict
                ? LauncherBootstrapState.Create(Root, _launcher100, _launcher100,
                    PendingLauncherActivation.Create(_launcher101, _launcher100, _launcher100,
                        LauncherActivationPhase.CandidateLaunchRecorded), failed: null)
                : null,
        };
        app.BeforeLoad = () =>
        {
            if (app.WriteLeaseCount == 2)
            {
                Assert.True(app.HoldsWriter);
                app.ReplaceState(journalConflict ? AppStateWithPendingMutation()
                    : AppState(_app101, _app100, managedRoot: Root + "-other"));
            }
        };
        var coordinator = new LauncherBootstrapCoordinator(Root, app.StatePath, app, launcherStore,
            new TraceLauncherRepository(app, _launcher100, _launcher101), FollowUpProcess(path, app));

        LauncherBootstrapResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(path < 3 ? _launcher101 : _launcher100, result.FailedLauncher);
        Assert.Equal(FollowUpPhase(path), launcherStore.Current!.Pending!.Phase);
        Assert.Equal(2, app.WriteLeaseCount);
        await AssertWriterReleasedAsync(app);
    }

    [Fact]
    public async Task RecordedRollbackReleasesWriterBeforeStartingFallbackProcess()
    {
        using var app = new CoordinationStateStore(AppState(_app101, _app100));
        var launcherStore = new RecordingLauncherStateStore(FollowUpLauncherState(0));
        var process = new TraceLauncherProcess(app);
        process.AtReady = () => process.Outcome = process.Starts.Count == 1
            ? LauncherProcessStartOutcome.StartFailed : LauncherProcessStartOutcome.Ready;
        var coordinator = new LauncherBootstrapCoordinator(Root, app.StatePath, app, launcherStore,
            new TraceLauncherRepository(app, _launcher100, _launcher101), process);

        LauncherBootstrapResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.RolledBack, result.Outcome);
        Assert.Equal([_launcher101, _launcher100], process.Starts);
        Assert.Equal(
            ["process:launcher:1.0.1", "process:writer:released", "process:launcher:1.0.0", "process:writer:released"],
            app.Trace.Where(entry => entry.StartsWith("process:", StringComparison.Ordinal)));
        Assert.Null(launcherStore.Current!.Pending);
        Assert.Equal(3, app.WriteLeaseCount);
        await AssertWriterReleasedAsync(app);
    }

    // The serialized launcher store asserts that the writer is still held when it saves.
    [Fact]
    public async Task ExistingLaunchFailureClearsGuardUnderWriter()
    {
        using var app = new CoordinationStateStore(FollowUpAppState(4));
        var launcherStore = new CoordinationLauncherStateStore(app, FollowUpLauncherState(4));
        var coordinator = new LauncherBootstrapCoordinator(Root, app.StatePath, app, launcherStore,
            new TraceLauncherRepository(app, _launcher100, _launcher101), FollowUpProcess(4, app));

        LauncherBootstrapResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StartFailed, result.Outcome);
        Assert.Equal(_launcher100, result.FailedLauncher);
        Assert.Null(launcherStore.State!.Pending);
        Assert.Equal(2, app.WriteLeaseCount);
        await AssertWriterReleasedAsync(app);
    }

    private static VersionManagerState FollowUpAppState(int path) =>
        path < 3 ? AppState(_app101, _app100) : AppState(_app100);

    private static LauncherBootstrapState FollowUpLauncherState(int path) => LauncherBootstrapState.Create(
        Root, _launcher100, _launcher100,
        path == 2 ? PendingLauncherActivation.Create(_launcher101, _launcher100, _launcher100,
            LauncherActivationPhase.RollbackLaunchRecorded) : null, failed: null);

    private static LauncherActivationPhase FollowUpPhase(int path) => path switch
    {
        0 or 1 => LauncherActivationPhase.CandidateLaunchRecorded,
        2 => LauncherActivationPhase.RollbackLaunchRecorded,
        _ => LauncherActivationPhase.ActiveLaunchRecorded,
    };

    private static TraceLauncherProcess FollowUpProcess(int path, CoordinationStateStore app) => new(app)
    {
        Outcome = path is 1 or 4 ? LauncherProcessStartOutcome.StartFailed : LauncherProcessStartOutcome.Ready,
    };

    private static void SetFollowUpLoadHook(CoordinationStateStore app, RecordingLauncherStateStore launcher,
        bool launcherLoad, Action hook)
    {
        if (launcherLoad)
        {
            launcher.BeforeLoad = hook;
        }
        else
        {
            app.BeforeLoad = hook;
        }
    }

    private static async Task AssertWriterReleasedAsync(CoordinationStateStore app)
    {
        Assert.False(app.HoldsWriter);
        using VersionManagerWriteLeaseResult competing = await FileSystemVersionManagerWriteLease.TryAcquireAsync(
            app.StatePath, TimeSpan.Zero, TestContext.Current.CancellationToken);
        Assert.True(competing.HoldsStatePath(app.StatePath));
    }
}
