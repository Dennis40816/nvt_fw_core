// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Persistence;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Coordination;

public sealed partial class LauncherBootstrapCoordinatorTests
{
    // Callers: candidate commit, rollback record, rollback commit, active READY, active failure.
    /// <summary>Exercises both state loads and both fault forms through all five callers.</summary>
    public static IEnumerable<object[]> StartupLoadFaultCases =>
        from caller in Enumerable.Range(0, 5)
        from launcherLoad in Enumerable.Range(0, 2)
        from cancelled in Enumerable.Range(0, 2)
        select new object[] { caller, launcherLoad == 1, cancelled == 1 };

    /// <summary>Pairs every follow-up caller with each distinct load or consistency issue.</summary>
    public static IEnumerable<object[]> StartupLoadIssueCases =>
        from caller in Enumerable.Range(0, 5)
        from issue in Enumerable.Range(0, 8)
        select new object[] { caller, issue };

    /// <summary>Faults propagate unchanged and release the writer even before a scope is returned.</summary>
    [Theory]
    [MemberData(nameof(StartupLoadFaultCases))]
    public async Task FollowUpLoadFaultReleasesWriter(int caller, bool launcherLoad, bool cancelled)
    {
        using var app = new CoordinationStateStore(FollowUpAppState(caller));
        var launcher = new RecordingLauncherStateStore(FollowUpLauncherState(caller));
        var process = new TraceLauncherProcess(app) { Outcome = FollowUpProcessOutcome(caller) };
        var cancellation = new CancellationToken(canceled: true);
        Exception fault = cancelled
            ? new OperationCanceledException(cancellation)
            : new IOException("Injected state reload failure.");
        Action failLoad = () =>
        {
            Assert.True(app.HoldsWriter);
            throw fault;
        };
        process.AtReady = () =>
        {
            app.BeforeLoad = launcherLoad ? null : failLoad;
            launcher.BeforeLoad = launcherLoad ? failLoad : null;
        };
        var coordinator = new LauncherBootstrapCoordinator(Root, app.StatePath, app, launcher,
            new TraceLauncherRepository(app, Launcher101, Launcher100), process);

        Exception observed = await Assert.ThrowsAnyAsync<Exception>(async () =>
            await coordinator.RunAsync(TestContext.Current.CancellationToken));

        Assert.Same(fault, observed);
        Assert.False(app.HoldsWriter);
        Assert.Equal(2, app.WriteLeaseCount);
        Assert.Equal(launcherLoad ? 2 : 1, launcher.LoadCount);
        using VersionManagerWriteLeaseResult next = await FileSystemVersionManagerWriteLease.TryAcquireAsync(
            app.StatePath, TimeSpan.Zero, TestContext.Current.CancellationToken);
        Assert.True(next.HoldsStatePath(app.StatePath));
        Assert.Equal(FollowUpInitialSaveCount(caller), launcher.SaveCount);
    }

    /// <summary>Load issues retain caller-specific outcomes and the exact failed launcher identity.</summary>
    [Theory]
    [MemberData(nameof(StartupLoadIssueCases))]
    public async Task FollowUpLoadIssueKeepsCallerMapping(int caller, int issue)
    {
        using var app = new CoordinationStateStore(FollowUpAppState(caller));
        var launcher = new RecordingLauncherStateStore(FollowUpLauncherState(caller));
        var process = new TraceLauncherProcess(app) { Outcome = FollowUpProcessOutcome(caller) };
        process.AtReady = () => SetFollowUpLoadIssue(issue, app, launcher);
        var coordinator = new LauncherBootstrapCoordinator(Root, app.StatePath, app, launcher,
            new TraceLauncherRepository(app, Launcher101, Launcher100), process);

        LauncherBootstrapResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(FollowUpIssueOutcome(caller, issue), result.Outcome);
        Assert.Equal(caller < 3 ? Launcher101 : Launcher100, result.FailedLauncher);
        Assert.Null(result.RunningLauncher);
        Assert.False(app.HoldsWriter);
        Assert.Equal(2, app.WriteLeaseCount);
        Assert.All(app.Waits, AssertStartupWriterLeaseTimeout);
        Assert.Equal(caller == 4 && issue == 3 ? 2 : FollowUpInitialSaveCount(caller), launcher.SaveCount);
        Assert.Single(process.Starts);
    }

    /// <summary>Writer contention preserves each caller's failed identity without reloading either state.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task FollowUpWriterContentionKeepsCallerMapping(int caller)
    {
        var app = new RecordingAppStateStore(FollowUpAppState(caller)) { BusyLeaseAt = 2 };
        var launcher = new RecordingLauncherStateStore(FollowUpLauncherState(caller));
        var process = new RecordingLauncherProcess(FollowUpProcessOutcome(caller));

        LauncherBootstrapResult result = await Create(app, launcher,
            new RecordingLauncherRepository(Launcher101, Launcher100), process)
            .RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StateUnavailable, result.Outcome);
        Assert.Equal(caller < 3 ? Launcher101 : Launcher100, result.FailedLauncher);
        Assert.Null(result.RunningLauncher);
        Assert.Equal(1, app.LoadCount);
        Assert.Equal(1, launcher.LoadCount);
        Assert.Equal(FollowUpInitialSaveCount(caller), launcher.SaveCount);
        Assert.Equal(2, app.WriterLeaseTimeouts.Count);
        Assert.All(app.WriterLeaseTimeouts, AssertStartupWriterLeaseTimeout);
        Assert.Single(process.Started);
    }

    /// <summary>The rollback process can acquire the real writer before reporting READY.</summary>
    [Fact]
    public async Task RollbackProcessStartsAfterWriterRelease()
    {
        using var app = new CoordinationStateStore(AppState(App101, App100));
        var launcher = new RecordingLauncherStateStore(FollowUpLauncherState(0));
        var process = new TraceLauncherProcess(app);
        process.AtReady = () => process.Outcome = process.Starts.Count == 1
            ? LauncherProcessStartOutcome.StartFailed : LauncherProcessStartOutcome.Ready;
        var coordinator = new LauncherBootstrapCoordinator(Root, app.StatePath, app, launcher,
            new TraceLauncherRepository(app, Launcher101, Launcher100), process);

        LauncherBootstrapResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.RolledBack, result.Outcome);
        Assert.Equal(Launcher100, result.RunningLauncher);
        Assert.Equal(Launcher101, result.FailedLauncher);
        Assert.Equal([Launcher101, Launcher100], process.Starts);
        Assert.Equal(2, app.Trace.Count(entry => entry == "process:writer:released"));
        Assert.Equal(3, app.WriteLeaseCount);
        Assert.False(app.HoldsWriter);
        Assert.Null(launcher.Current!.Pending);
    }

    private static VersionManagerState FollowUpAppState(int caller)
    {
        return caller < 3 ? AppState(App101, App100) : AppState(App100);
    }

    private static LauncherBootstrapState FollowUpLauncherState(int caller)
    {
        LauncherBootstrapState state = LauncherBootstrapState.Create(
            Root, Launcher100, Launcher100, pending: null, failed: null);
        return caller == 2 ? state.Begin(Launcher101).RecordCandidateLaunch().RecordRollbackLaunch() : state;
    }

    private static LauncherProcessStartOutcome FollowUpProcessOutcome(int caller)
    {
        return caller is 1 or 4 ? LauncherProcessStartOutcome.StartFailed : LauncherProcessStartOutcome.Ready;
    }

    private static int FollowUpInitialSaveCount(int caller)
    {
        return caller < 2 ? 2 : caller == 2 ? 0 : 1;
    }

    private static void SetFollowUpLoadIssue(
        int issue, CoordinationStateStore app, RecordingLauncherStateStore launcher)
    {
        switch (issue)
        {
            case 0:
                app.LoadIssue = VersionManagerStateLoadIssue.Unavailable;
                break;
            case 1:
                app.LoadIssue = VersionManagerStateLoadIssue.Invalid;
                break;
            case 2:
                app.ReplaceState(AppState(App100, managedRoot: Path.Combine(Root, "other")));
                break;
            case 3:
                app.ReplaceState(AppStateWithPendingMutation());
                break;
            case 4:
                launcher.LoadOverride = new(null, LauncherBootstrapStateLoadIssue.Unavailable);
                break;
            case 5:
                launcher.LoadOverride = new(null, LauncherBootstrapStateLoadIssue.Invalid);
                break;
            case 6:
                launcher.LoadOverride = new(LauncherBootstrapState.Create(
                    Path.Combine(Root, "other"), null, null, null, null), LauncherBootstrapStateLoadIssue.None);
                break;
            case 7:
                launcher.LoadOverride = new(FollowUpLauncherState(0), LauncherBootstrapStateLoadIssue.None);
                break;
        }
    }

    private static LauncherBootstrapOutcome FollowUpIssueOutcome(int caller, int issue)
    {
        return (caller, issue) switch
        {
            (4, 3) => LauncherBootstrapOutcome.StartFailed,
            (>= 2, _) or (_, 7) => LauncherBootstrapOutcome.StateChanged,
            (_, 0 or 4) => LauncherBootstrapOutcome.StateUnavailable,
            (_, 1 or 5) => LauncherBootstrapOutcome.InvalidState,
            (_, 2 or 6) => LauncherBootstrapOutcome.ManagedRootMismatch,
            _ => LauncherBootstrapOutcome.AppMutationPending,
        };
    }
}
