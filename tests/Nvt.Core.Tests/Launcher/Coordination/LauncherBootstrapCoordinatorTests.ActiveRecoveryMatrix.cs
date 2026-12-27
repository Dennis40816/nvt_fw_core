// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;

using Nvt.Core.Launcher.Coordination;

using Xunit;

namespace Nvt.Core.Tests.Launcher.Coordination;

public sealed partial class LauncherBootstrapCoordinatorTests
{
    /// <summary>Candidate and rollback app journals recover an active Launcher only after exact exit.</summary>
    [Theory]
    [InlineData(VersionActivationPhase.CandidateLaunchRecorded, ManagedProcessLifetimeStatus.Active)]
    [InlineData(VersionActivationPhase.CandidateLaunchRecorded, ManagedProcessLifetimeStatus.Unavailable)]
    [InlineData(VersionActivationPhase.CandidateLaunchRecorded, ManagedProcessLifetimeStatus.Exited)]
    [InlineData(VersionActivationPhase.RollbackLaunchRecorded, ManagedProcessLifetimeStatus.Active)]
    [InlineData(VersionActivationPhase.RollbackLaunchRecorded, ManagedProcessLifetimeStatus.Unavailable)]
    [InlineData(VersionActivationPhase.RollbackLaunchRecorded, ManagedProcessLifetimeStatus.Exited)]
    public async Task AppRecoveryPhaseAllowsOnlyAuthoritativelyExitedActiveLauncher(
        VersionActivationPhase appPhase,
        ManagedProcessLifetimeStatus lifetime)
    {
        var appStore = new RecordingAppStateStore(AppActivationState(appPhase));
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null)
                .RecordActiveLaunch());
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);
        process.LauncherLifetimeStatuses.Enqueue(lifetime);

        LauncherBootstrapResult result = await Create(
            appStore,
            launcherStore,
            new RecordingLauncherRepository(_launcher100),
            process).RunAsync(TestContext.Current.CancellationToken);

        if (lifetime == ManagedProcessLifetimeStatus.Exited)
        {
            Assert.Equal(LauncherBootstrapOutcome.Ready, result.Outcome);
            Assert.Equal([_launcher100], process.Started);
            Assert.Null(launcherStore.Current!.Pending);
        }
        else
        {
            Assert.Equal(LauncherBootstrapOutcome.TerminationUnconfirmed, result.Outcome);
            Assert.Empty(process.Started);
            Assert.Equal(LauncherActivationPhase.ActiveLaunchRecorded, launcherStore.Current!.Pending?.Phase);
        }
        Assert.Equal(appPhase, appStore.ReadyState.PendingActivation?.Phase);
    }

    /// <summary>A power cut while clearing the active Launcher guard preserves both durable journals.</summary>
    [Theory]
    [InlineData(VersionActivationPhase.CandidateLaunchRecorded)]
    [InlineData(VersionActivationPhase.RollbackLaunchRecorded)]
    public async Task ActiveLauncherRecoveryPowerCutPreservesBothJournals(
        VersionActivationPhase appPhase)
    {
        var appStore = new RecordingAppStateStore(AppActivationState(appPhase));
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null)
                .RecordActiveLaunch())
        {
            FailSaveAt = 1,
        };
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);
        process.LauncherLifetimeStatuses.Enqueue(ManagedProcessLifetimeStatus.Exited);

        LauncherBootstrapResult result = await Create(
            appStore,
            launcherStore,
            new RecordingLauncherRepository(_launcher100),
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StateUnavailable, result.Outcome);
        Assert.Empty(process.Started);
        Assert.Equal(appPhase, appStore.ReadyState.PendingActivation?.Phase);
        Assert.Equal(LauncherActivationPhase.ActiveLaunchRecorded, launcherStore.Current!.Pending?.Phase);
    }

    /// <summary>Candidate or rollback journals on both authorities never bypass cross-journal exclusion.</summary>
    [Theory]
    [InlineData(VersionActivationPhase.CandidateLaunchRecorded, 1)]
    [InlineData(VersionActivationPhase.CandidateLaunchRecorded, 2)]
    [InlineData(VersionActivationPhase.RollbackLaunchRecorded, 1)]
    [InlineData(VersionActivationPhase.RollbackLaunchRecorded, 2)]
    public async Task NonActiveCrossJournalCombinationsRemainFailClosed(
        VersionActivationPhase appPhase,
        int launcherPhaseValue)
    {
        LauncherActivationPhase launcherPhase = (LauncherActivationPhase)launcherPhaseValue;
        LauncherBootstrapState launcherState = LauncherBootstrapState.Create(
                Root,
                _launcher100,
                _launcher100,
                pending: null,
                failed: null)
            .Begin(_launcher101)
            .RecordCandidateLaunch();
        if (launcherPhase == LauncherActivationPhase.RollbackLaunchRecorded)
        {
            launcherState = launcherState.RecordRollbackLaunch();
        }
        var launcherStore = new RecordingLauncherStateStore(launcherState);
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);

        LauncherBootstrapResult result = await Create(
            new RecordingAppStateStore(AppActivationState(appPhase)),
            launcherStore,
            new RecordingLauncherRepository(_launcher100, _launcher101),
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.AppMutationPending, result.Outcome);
        Assert.Empty(process.Started);
        Assert.Equal(0, launcherStore.SaveCount);
        Assert.Equal(launcherPhase, launcherStore.Current!.Pending?.Phase);
    }

    /// <summary>Either unconfirmed exit preserves both ordinary attempts and blocks a second launch.</summary>
    [Theory]
    [InlineData(ManagedProcessLifetimeStatus.Active, ManagedProcessLifetimeStatus.Exited)]
    [InlineData(ManagedProcessLifetimeStatus.Unavailable, ManagedProcessLifetimeStatus.Exited)]
    [InlineData(ManagedProcessLifetimeStatus.Exited, ManagedProcessLifetimeStatus.Active)]
    [InlineData(ManagedProcessLifetimeStatus.Exited, ManagedProcessLifetimeStatus.Unavailable)]
    public async Task DualActiveGuardsRemainWhenEitherExitIsUnconfirmed(
        ManagedProcessLifetimeStatus appLifetime,
        ManagedProcessLifetimeStatus launcherLifetime)
    {
        var appStore = new RecordingAppStateStore(
            VersionActivationPolicy.RecordActiveLaunch(AppState(_app100)));
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null)
                .RecordActiveLaunch());
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);
        process.ApplicationLifetimeStatuses.Enqueue(appLifetime);
        process.LauncherLifetimeStatuses.Enqueue(launcherLifetime);

        LauncherBootstrapResult result = await Create(
            appStore,
            launcherStore,
            new RecordingLauncherRepository(_launcher100),
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.AppMutationPending, result.Outcome);
        Assert.Null(result.FailedLauncher);
        Assert.Empty(appLifetime == ManagedProcessLifetimeStatus.Exited
            ? process.LauncherLifetimeStatuses
            : process.ApplicationLifetimeStatuses);
        Assert.Empty(process.Started);
        Assert.Equal(0, appStore.SaveCount);
        Assert.Equal(0, launcherStore.SaveCount);
    }

    /// <summary>Launcher recovery waits for both exits before clearing the ordinary app attempt.</summary>
    [Theory]
    [InlineData(LauncherActivationPhase.CandidateLaunchRecorded, ManagedProcessLifetimeStatus.Exited, ManagedProcessLifetimeStatus.Active)]
    [InlineData(LauncherActivationPhase.CandidateLaunchRecorded, ManagedProcessLifetimeStatus.Exited, ManagedProcessLifetimeStatus.Unavailable)]
    [InlineData(LauncherActivationPhase.CandidateLaunchRecorded, ManagedProcessLifetimeStatus.Active, ManagedProcessLifetimeStatus.Exited)]
    [InlineData(LauncherActivationPhase.CandidateLaunchRecorded, ManagedProcessLifetimeStatus.Unavailable, ManagedProcessLifetimeStatus.Exited)]
    [InlineData(LauncherActivationPhase.RollbackLaunchRecorded, ManagedProcessLifetimeStatus.Exited, ManagedProcessLifetimeStatus.Active)]
    [InlineData(LauncherActivationPhase.RollbackLaunchRecorded, ManagedProcessLifetimeStatus.Exited, ManagedProcessLifetimeStatus.Unavailable)]
    [InlineData(LauncherActivationPhase.RollbackLaunchRecorded, ManagedProcessLifetimeStatus.Active, ManagedProcessLifetimeStatus.Exited)]
    [InlineData(LauncherActivationPhase.RollbackLaunchRecorded, ManagedProcessLifetimeStatus.Unavailable, ManagedProcessLifetimeStatus.Exited)]
    public async Task ApplicationActiveGuardWithLauncherRecoveryJournalWaitsForBothExits(
        LauncherActivationPhase launcherPhase,
        ManagedProcessLifetimeStatus appLifetime,
        ManagedProcessLifetimeStatus launcherLifetime)
    {
        PendingLauncherActivation pending = PendingLauncherActivation.Create(
            _launcher101, _launcher100, _launcher100, launcherPhase);
        var appStore = new RecordingAppStateStore(
            VersionActivationPolicy.RecordActiveLaunch(AppState(_app100)));
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending, failed: null));
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);
        process.ApplicationLifetimeStatuses.Enqueue(appLifetime);
        process.LauncherLifetimeStatuses.Enqueue(launcherLifetime);
        LauncherBootstrapCoordinator coordinator = Create(
            appStore, launcherStore, new RecordingLauncherRepository(_launcher100, _launcher101), process);

        LauncherBootstrapResult blocked = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.AppMutationPending, blocked.Outcome);
        Assert.Null(blocked.FailedLauncher);
        Assert.Empty(process.Started);
        Assert.Equal(0, appStore.SaveCount);
        Assert.Equal(0, launcherStore.SaveCount);

        process.LauncherLifetimeStatuses.Enqueue(ManagedProcessLifetimeStatus.Exited);
        process.ApplicationLifetimeStatuses.Enqueue(ManagedProcessLifetimeStatus.Exited);
        LauncherBootstrapResult recovered = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.RolledBack, recovered.Outcome);
        Assert.Equal(_launcher100, Assert.Single(process.Started));
        Assert.Equal(_launcher101, recovered.FailedLauncher);
        Assert.Equal(1, appStore.SaveCount);
        Assert.Null(appStore.ReadyState.PendingActivation);
        Assert.Equal(launcherPhase == LauncherActivationPhase.CandidateLaunchRecorded ? 2 : 1, launcherStore.SaveCount);
        Assert.Null(launcherStore.Current!.Pending);
    }

    /// <summary>An exited Launcher can retry the same application request after an interrupted start.</summary>
    [Theory]
    [InlineData(ManagedProcessLifetimeStatus.Active)]
    [InlineData(ManagedProcessLifetimeStatus.Unavailable)]
    public async Task LauncherActiveGuardWithRequestedApplicationWaitsForExit(ManagedProcessLifetimeStatus lifetime)
    {
        var appStore = new RecordingAppStateStore(AppStateWithPendingActivation());
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null)
                .RecordActiveLaunch());
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);
        process.LauncherLifetimeStatuses.Enqueue(lifetime);
        process.LauncherLifetimeStatuses.Enqueue(ManagedProcessLifetimeStatus.Exited);
        LauncherBootstrapCoordinator coordinator = Create(
            appStore, launcherStore, new RecordingLauncherRepository(_launcher100), process);

        LauncherBootstrapResult blocked = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.AppMutationPending, blocked.Outcome);
        Assert.Null(blocked.FailedLauncher);
        Assert.Empty(process.Started);
        Assert.Equal(0, appStore.SaveCount);
        Assert.Equal(0, launcherStore.SaveCount);

        LauncherBootstrapResult recovered = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.Ready, recovered.Outcome);
        Assert.Equal([_launcher100], process.Started);
        Assert.Equal(0, appStore.SaveCount);
        Assert.Equal(VersionActivationPhase.Requested, appStore.ReadyState.PendingActivation?.Phase);
        Assert.Equal(3, launcherStore.SaveCount);
        Assert.Null(launcherStore.Current!.Pending);
    }

    /// <summary>A power cut while clearing the Desktop guard preserves the exact active attempt.</summary>
    [Fact]
    public async Task ApplicationGuardRecoveryPowerCutPreservesGuard()
    {
        var appStore = new RecordingAppStateStore(
            VersionActivationPolicy.RecordActiveLaunch(AppState(_app100)))
        {
            FailSaveAt = 1,
        };
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null));
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);
        process.ApplicationLifetimeStatuses.Enqueue(ManagedProcessLifetimeStatus.Exited);

        LauncherBootstrapResult result = await Create(
            appStore,
            launcherStore,
            new RecordingLauncherRepository(_launcher100),
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StateUnavailable, result.Outcome);
        Assert.Empty(process.Started);
        Assert.Equal(VersionActivationPhase.ActiveLaunchRecorded, appStore.ReadyState.PendingActivation?.Phase);
        Assert.Equal(0, launcherStore.SaveCount);
    }

    private static VersionManagerState AppActivationState(VersionActivationPhase phase)
    {
        VersionManagerState requested = AppStateWithPendingActivation();
        VersionManagerState candidate = VersionActivationPolicy.RecordCandidateLaunch(requested);
        return phase == VersionActivationPhase.CandidateLaunchRecorded
            ? candidate
            : phase == VersionActivationPhase.RollbackLaunchRecorded
                ? VersionActivationPolicy.RecordRollbackLaunch(candidate, _app101).State
                : throw new ArgumentOutOfRangeException(nameof(phase));
    }
}
