// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Setup;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Coordination;

/// <summary>Locks the rollback-safe launcher activation transaction and its power phases.</summary>
public sealed partial class LauncherBootstrapCoordinatorTests
{
    private static readonly ManagedAppVersion _app100 = ManagedAppVersion.Parse("1.0.0");
    private static readonly ManagedAppVersion _app101 = ManagedAppVersion.Parse("1.0.1");
    private static readonly ManagedLauncherIdentity _launcher100 = Identity(_app100, "1.0.0", 'a');
    private static readonly ManagedLauncherIdentity _launcher101 = Identity(_app101, "1.1.0", 'b');

    /// <summary>First launch becomes trusted only after nested readiness and durable reload.</summary>
    [Fact]
    public async Task FirstVerifiedLauncherBecomesActiveOnlyAfterReadyAndDurableReload()
    {
        var appStore = new RecordingAppStateStore(AppState(_app100));
        var launcherStore = new RecordingLauncherStateStore(load: null);
        var repository = new RecordingLauncherRepository(_launcher100);
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);
        LauncherBootstrapCoordinator coordinator = Create(appStore, launcherStore, repository, process);

        LauncherBootstrapResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.Ready, result.Outcome);
        Assert.Equal(_launcher100, result.RunningLauncher);
        Assert.Equal(_launcher100, launcherStore.Current!.Active);
        Assert.Equal(_launcher100, launcherStore.Current.LastKnownGood);
        Assert.Null(launcherStore.Current.Pending);
        Assert.Equal(3, launcherStore.SaveCount);
        Assert.Equal(2, appStore.LoadCount);
        Assert.Equal(2, launcherStore.LoadCount);
        Assert.Equal([_launcher100], process.Started);
        AssertStartupWaits(appStore, 2);
    }

    /// <summary>After rollback, the next startup verifies only the prior launcher even if the candidate is gone or damaged.</summary>
    [Theory]
    [InlineData(LauncherProcessStartOutcome.StartFailed, InstalledLauncherIssue.None)]
    [InlineData(LauncherProcessStartOutcome.StartFailed, InstalledLauncherIssue.Unavailable)]
    [InlineData(LauncherProcessStartOutcome.StartFailed, InstalledLauncherIssue.Tampered)]
    [InlineData(LauncherProcessStartOutcome.ExitedBeforeReady, InstalledLauncherIssue.None)]
    public async Task FailedCandidateRollsBackOnlyToExactPriorLauncher(LauncherProcessStartOutcome failure, InstalledLauncherIssue candidateIssue)
    {
        var appStore = new RecordingAppStateStore(AppState(_app101, _app100));
        var launcherStore = new RecordingLauncherStateStore(LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null));
        var repository = new RecordingLauncherRepository(_launcher101, _launcher100);
        var process = new RecordingLauncherProcess(failure, LauncherProcessStartOutcome.Ready);
        LauncherBootstrapCoordinator coordinator = Create(appStore, launcherStore, repository, process);

        LauncherBootstrapResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.RolledBack, result.Outcome);
        Assert.Equal(_launcher100, result.RunningLauncher);
        Assert.Equal(_launcher101, result.FailedLauncher);
        Assert.Equal([_launcher101, _launcher100], process.Started);
        Assert.Equal(_launcher100, launcherStore.Current!.Active);
        Assert.Equal(_launcher100, launcherStore.Current.LastKnownGood);
        Assert.Equal(_launcher101, launcherStore.Current.Failed);
        Assert.Null(launcherStore.Current.Pending);
        AssertStartupWaits(appStore, 3);

        int verificationsBeforeRestart = repository.VerifyCount;
        repository.Issues[_app101] = candidateIssue;
        LauncherBootstrapResult next = await coordinator.RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(LauncherBootstrapOutcome.Ready, next.Outcome);
        Assert.Equal([_launcher101, _launcher100, _launcher100], process.Started);
        Assert.Equal(verificationsBeforeRestart + 1, repository.VerifyCount);
        Assert.Equal(_launcher100, next.RunningLauncher);
        Assert.Equal(_launcher101, launcherStore.Current.Failed);
        Assert.Null(launcherStore.Current.Pending);
    }

    /// <summary>The same app can reach READY by explicit reactivation or by automatic rollback.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnlyReactivatingFailedLauncherOwnerAllowsRetryOnNextStartup(bool reactivateOwner)
    {
        VersionManagerState requested = AppStateWithPendingActivation();
        VersionManagerState ready = VersionActivationPolicy.CommitReady(
            VersionActivationPolicy.RecordCandidateLaunch(requested), _app101);
        if (!reactivateOwner)
        {
            requested = VersionActivationPolicy.BeginActivation(ready, _app100);
            ready = VersionActivationPolicy.CommitRollback(
                VersionActivationPolicy.RecordRollbackLaunch(requested, _app100).State, _app101);
        }
        var appStore = new RecordingAppStateStore(requested) { StateAfterFirstLoad = ready };
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: _launcher101));
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);
        var repository = new RecordingLauncherRepository(_launcher100, _launcher101);
        var coordinator = Create(appStore, launcherStore, repository, process);

        LauncherBootstrapResult activation = await coordinator.RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(LauncherBootstrapOutcome.Ready, activation.Outcome);
        Assert.Equal(_launcher100, activation.RunningLauncher);
        Assert.Equal(reactivateOwner ? null : _launcher101, launcherStore.Current!.Failed);

        ManagedLauncherIdentity expected = reactivateOwner ? _launcher101 : _launcher100;
        LauncherBootstrapResult next = await coordinator.RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(LauncherBootstrapOutcome.Ready, next.Outcome);
        Assert.Equal([_launcher100, expected], process.Started);
        Assert.Equal(expected, launcherStore.Current.Active);
    }

    /// <summary>Launcher waits for the writer at selection and again before committing READY.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task StartupWaitsForWriterReleaseAndCommitsReady(int attempt)
    {
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var appStore = new RecordingAppStateStore(AppState(_app100))
        {
            Contention = (attempt, released.Task, time),
        };
        var launcherStore = new RecordingLauncherStateStore(load: null);
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);

        Task<LauncherBootstrapResult> running = Create(
            appStore, launcherStore, new RecordingLauncherRepository(_launcher100), process)
            .RunAsync(TestContext.Current.CancellationToken).AsTask();
        AssertStartupWaits(appStore, attempt);
        time.Advance(ManagedLauncherEntryCoordinator.StartupHangGuard - TimeSpan.FromTicks(1));
        Assert.False(running.IsCompleted);
        released.SetResult();

        Assert.Equal(LauncherBootstrapOutcome.Ready, (await running).Outcome);
        Assert.Equal([_launcher100], process.Started);
        Assert.Equal(_launcher100, launcherStore.Current!.Active);
        Assert.Null(launcherStore.Current.Pending);
    }

    /// <summary>Lifetime cancellation stops a pending writer acquisition before any state read or launch.</summary>
    [Fact]
    public async Task CancellationWhileWaitingForStartupWriterStopsBeforeLaunch()
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var appStore = new RecordingAppStateStore(AppState(_app100))
        {
            Contention = (1, released.Task, new ManualTimeProvider(DateTimeOffset.UnixEpoch)),
        };
        var launcherStore = new RecordingLauncherStateStore(load: null);
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);

        Task<LauncherBootstrapResult> running = Create(
            appStore, launcherStore, new RecordingLauncherRepository(_launcher100), process)
            .RunAsync(lifetime.Token).AsTask();
        Assert.False(running.IsCompleted);
        await lifetime.CancelAsync();

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => running.WaitAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, appStore.LoadCount);
        Assert.Equal(0, launcherStore.LoadCount);
        Assert.Empty(process.Started);
    }

    /// <summary>Interrupted READY commit recovers the fallback once without suppressing the candidate.</summary>
    [Fact]
    public async Task CandidateReadyCommitWriterFailurePreservesRecordedCandidate()
    {
        var appStore = new RecordingAppStateStore(AppState(_app101, _app100))
        {
            UnavailableLeaseAt = 2,
        };
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null));

        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);
        var repository = new RecordingLauncherRepository(_launcher101, _launcher100);
        var coordinator = Create(appStore, launcherStore, repository, process);
        LauncherBootstrapResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StateUnavailable, result.Outcome);
        AssertStartupWaits(appStore, 2);
        Assert.Equal(LauncherActivationPhase.CandidateLaunchRecorded, launcherStore.Current!.Pending?.Phase);

        LauncherBootstrapResult recovery = await coordinator.RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(LauncherBootstrapOutcome.RolledBack, recovery.Outcome);
        Assert.Equal(_launcher100, recovery.RunningLauncher);
        Assert.Null(launcherStore.Current.Failed);

        LauncherBootstrapResult retry = await coordinator.RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(LauncherBootstrapOutcome.Ready, retry.Outcome);
        Assert.Equal([_launcher101, _launcher100, _launcher101], process.Started);
        Assert.Equal(_launcher101, launcherStore.Current.Active);
    }

    /// <summary>An unavailable writer while recording rollback preserves the recorded candidate and stays StateUnavailable.</summary>
    [Fact]
    public async Task RollbackRecordWriterFailurePreservesRecordedCandidate()
    {
        var appStore = new RecordingAppStateStore(AppState(_app101, _app100))
        {
            UnavailableLeaseAt = 2,
        };
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null));

        LauncherBootstrapResult result = await Create(
            appStore,
            launcherStore,
            new RecordingLauncherRepository(_launcher101, _launcher100),
            new RecordingLauncherProcess(LauncherProcessStartOutcome.StartFailed))
            .RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StateUnavailable, result.Outcome);
        AssertStartupWaits(appStore, 2);
        Assert.Equal(LauncherActivationPhase.CandidateLaunchRecorded, launcherStore.Current!.Pending?.Phase);
    }

    /// <summary>An unavailable writer after rollback READY preserves the rollback record and stays StateUnavailable.</summary>
    [Fact]
    public async Task RollbackReadyCommitWriterFailurePreservesRecordedRollback()
    {
        var appStore = new RecordingAppStateStore(AppState(_app101, _app100))
        {
            UnavailableLeaseAt = 3,
        };
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null));

        LauncherBootstrapResult result = await Create(
            appStore,
            launcherStore,
            new RecordingLauncherRepository(_launcher101, _launcher100),
            new RecordingLauncherProcess(
                LauncherProcessStartOutcome.StartFailed,
                LauncherProcessStartOutcome.Ready))
            .RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StateUnavailable, result.Outcome);
        AssertStartupWaits(appStore, 3);
        Assert.Equal(LauncherActivationPhase.RollbackLaunchRecorded, launcherStore.Current!.Pending?.Phase);
        Assert.Equal(_launcher101, launcherStore.Current.Failed);
    }

    /// <summary>An unavailable writer after an existing launch preserves its guard and stays StateUnavailable.</summary>
    [Theory]
    [InlineData((int)LauncherProcessStartOutcome.Ready)]
    [InlineData((int)LauncherProcessStartOutcome.StartFailed)]
    public async Task ExistingLauncherFollowUpWriterFailurePreservesActiveGuard(
        int processOutcomeValue)
    {
        var processOutcome = (LauncherProcessStartOutcome)processOutcomeValue;
        var appStore = new RecordingAppStateStore(AppState(_app100))
        {
            UnavailableLeaseAt = 2,
        };
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null));

        LauncherBootstrapResult result = await Create(
            appStore,
            launcherStore,
            new RecordingLauncherRepository(_launcher100),
            new RecordingLauncherProcess(processOutcome))
            .RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StateUnavailable, result.Outcome);
        AssertStartupWaits(appStore, 2);
        Assert.Equal(LauncherActivationPhase.ActiveLaunchRecorded, launcherStore.Current!.Pending?.Phase);
    }

    /// <summary>A writer held past the hang guard ends startup without changing the recorded launcher state.</summary>
    [Theory]
    [InlineData(1, (int)LauncherBootstrapOutcome.Busy)]
    [InlineData(2, (int)LauncherBootstrapOutcome.StateUnavailable)]
    public async Task WriterHeldPastHangGuardKeepsRecordedLauncherState(int attempt, int expectedValue)
    {
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var neverReleased = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var appStore = new RecordingAppStateStore(AppState(_app100))
        {
            Contention = (attempt, neverReleased.Task, time),
        };
        LauncherBootstrapState recorded =
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null);
        var launcherStore = new RecordingLauncherStateStore(recorded);

        Task<LauncherBootstrapResult> running = Create(
            appStore,
            launcherStore,
            new RecordingLauncherRepository(_launcher100),
            new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready))
            .RunAsync(TestContext.Current.CancellationToken).AsTask();
        AssertStartupWaits(appStore, attempt);
        time.Advance(ManagedLauncherEntryCoordinator.StartupHangGuard);

        Assert.Equal((LauncherBootstrapOutcome)expectedValue, (await running).Outcome);
        Assert.Equal(0, appStore.SaveCount);
        Assert.Equal(_launcher100, launcherStore.Current!.Active);
        Assert.Equal(
            attempt == 1 ? null : LauncherActivationPhase.ActiveLaunchRecorded,
            launcherStore.Current.Pending?.Phase);
    }

    private static void AssertStartupWaits(RecordingAppStateStore store, int count)
    {
        Assert.Equal(
            Enumerable.Repeat(ManagedLauncherEntryCoordinator.StartupHangGuard, count),
            store.WriterLeaseTimeouts);
    }

    /// <summary>An uncertain recorded candidate is never started twice.</summary>
    [Fact]
    public async Task RestartFromRecordedCandidateNeverStartsCandidateAgain()
    {
        var pending = PendingLauncherActivation.Create(
            _launcher101,
            _launcher100,
            _launcher100,
            LauncherActivationPhase.CandidateLaunchRecorded);
        var appStore = new RecordingAppStateStore(AppState(_app101, _app100));
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending, failed: null));
        var repository = new RecordingLauncherRepository(_launcher101, _launcher100);
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);

        LauncherBootstrapResult result = await Create(
            appStore,
            launcherStore,
            repository,
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.RolledBack, result.Outcome);
        Assert.Equal([_launcher100], process.Started);
        Assert.DoesNotContain(_launcher101, process.Started);
    }

    /// <summary>A recorded rollback retries only the exact durable fallback.</summary>
    [Fact]
    public async Task RestartFromRecordedRollbackRetriesOnlyRecordedFallback()
    {
        var pending = PendingLauncherActivation.Create(
            _launcher101,
            _launcher100,
            _launcher100,
            LauncherActivationPhase.RollbackLaunchRecorded);
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending, failed: null));
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);

        LauncherBootstrapResult result = await Create(
            new RecordingAppStateStore(AppState(_app101, _app100)),
            launcherStore,
            new RecordingLauncherRepository(_launcher101, _launcher100),
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.RolledBack, result.Outcome);
        Assert.Equal([_launcher100], process.Started);
    }

    /// <summary>Tamper and protocol failures cause no process start or durable mutation.</summary>
    [Theory]
    [InlineData((int)InstalledLauncherIssue.Tampered, (int)LauncherBootstrapOutcome.DamagedLauncher)]
    [InlineData((int)InstalledLauncherIssue.ProtocolMismatch, (int)LauncherBootstrapOutcome.ProtocolMismatch)]
    public async Task VerificationFailureNeverStartsOrMutatesLauncher(
        int issueValue,
        int expectedValue)
    {
        var issue = (InstalledLauncherIssue)issueValue;
        var expected = (LauncherBootstrapOutcome)expectedValue;
        var initial = LauncherBootstrapState.Create(
            Root,
            _launcher100,
            _launcher100,
            pending: null,
            failed: null);
        var launcherStore = new RecordingLauncherStateStore(initial);
        var repository = new RecordingLauncherRepository(_launcher101) { ForcedIssue = issue };
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);

        LauncherBootstrapResult result = await Create(
            new RecordingAppStateStore(AppState(_app101, _app100)),
            launcherStore,
            repository,
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Outcome);
        Assert.Empty(process.Started);
        Assert.Equal(0, launcherStore.SaveCount);
        Assert.Same(initial, launcherStore.Current);
    }

    /// <summary>Two roots cannot share one state path and mutate launcher authority.</summary>
    [Fact]
    public async Task DifferentManagedRootSharingStatePathFailsBeforeInventoryOrMutation()
    {
        var appStore = new RecordingAppStateStore(AppState(_app100, managedRoot: Root + "-other"));
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null));
        var repository = new RecordingLauncherRepository(_launcher100);
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);

        LauncherBootstrapResult result = await Create(
            appStore,
            launcherStore,
            repository,
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.ManagedRootMismatch, result.Outcome);
        Assert.Equal(0, repository.VerifyCount);
        Assert.Equal(0, launcherStore.LoadCount);
        Assert.Equal(0, launcherStore.SaveCount);
        Assert.Empty(process.Started);
    }

    /// <summary>Failure to reload after READY leaves the power-safe candidate phase.</summary>
    [Fact]
    public async Task PostReadyReloadFailureLeavesRecordedCandidateForPowerSafeRollback()
    {
        var appStore = new RecordingAppStateStore(AppState(_app101, _app100))
        {
            FailLoadAfter = 1,
        };
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null));

        LauncherBootstrapResult result = await Create(
            appStore,
            launcherStore,
            new RecordingLauncherRepository(_launcher101, _launcher100),
            new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready))
            .RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StateUnavailable, result.Outcome);
        Assert.Equal(
            LauncherActivationPhase.CandidateLaunchRecorded,
            launcherStore.Current!.Pending!.Phase);
        Assert.Equal(_launcher100, launcherStore.Current.Active);
    }

    /// <summary>A requested transaction resumes only its exact candidate.</summary>
    [Fact]
    public async Task RestartFromRequestedStartsOnlyTheRecordedCandidate()
    {
        var pending = PendingLauncherActivation.Create(
            _launcher101,
            _launcher100,
            _launcher100,
            LauncherActivationPhase.Requested);
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending, failed: null));
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);

        LauncherBootstrapResult result = await Create(
            new RecordingAppStateStore(AppState(_app101, _app100)),
            launcherStore,
            new RecordingLauncherRepository(_launcher101, _launcher100),
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.Ready, result.Outcome);
        Assert.Equal([_launcher101], process.Started);
        Assert.Equal(_launcher101, launcherStore.Current!.Active);
    }

    /// <summary>Every candidate journal save is fail-closed at its exact phase.</summary>
    [Theory]
    [InlineData(1, 0, -1)]
    [InlineData(2, 0, (int)LauncherActivationPhase.Requested)]
    [InlineData(3, 1, (int)LauncherActivationPhase.CandidateLaunchRecorded)]
    public async Task EveryCandidateStateSaveFailureFailsClosed(
        int failedSave,
        int expectedStarts,
        int expectedPhaseValue)
    {
        LauncherActivationPhase? expectedPhase = expectedPhaseValue < 0
            ? null
            : (LauncherActivationPhase)expectedPhaseValue;
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null))
        {
            FailSaveAt = failedSave,
        };
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);

        LauncherBootstrapResult result = await Create(
            new RecordingAppStateStore(AppState(_app101, _app100)),
            launcherStore,
            new RecordingLauncherRepository(_launcher101, _launcher100),
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StateUnavailable, result.Outcome);
        Assert.Equal(expectedStarts, process.Started.Count);
        Assert.Equal(expectedPhase, launcherStore.Current!.Pending?.Phase);
        Assert.Equal(_launcher100, launcherStore.Current.Active);
    }

    /// <summary>Changed app admission after outer READY aborts launcher commit.</summary>
    [Fact]
    public async Task ChangedCommittedAppAdmissionAfterOuterReadyAbortsLauncherCommit()
    {
        VersionManagerState original = AppState(_app101, _app100);
        var changed = VersionManagerState.Create(
            updateSource: null,
            _app101,
            _app100,
            [
                new ManagedVersionAdmission(_app101, "replacement-admission", new string('d', 64)),
                new ManagedVersionAdmission(_app100, $"admission-{_app100}", new string('c', 64)),
            ],
            pendingActivation: null,
            failedActivationVersion: null,
            retentionReviewDue: false,
            managedRootIdentity: Root);
        var appStore = new RecordingAppStateStore(original)
        {
            StateAfterFirstLoad = changed,
        };
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null));

        LauncherBootstrapResult result = await Create(
            appStore,
            launcherStore,
            new RecordingLauncherRepository(_launcher101, _launcher100),
            new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready))
            .RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StateChanged, result.Outcome);
        Assert.Equal(LauncherActivationPhase.CandidateLaunchRecorded, launcherStore.Current!.Pending!.Phase);
        Assert.Equal(_launcher100, launcherStore.Current.Active);
    }

    /// <summary>Pending app filesystem mutation prevents any launcher process or state change.</summary>
    [Fact]
    public async Task PendingAppMutationStartsNoProcessAndMutatesNoLauncherState()
    {
        VersionManagerState appState = AppStateWithPendingMutation();
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null));
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);

        LauncherBootstrapResult result = await Create(
            new RecordingAppStateStore(appState),
            launcherStore,
            new RecordingLauncherRepository(_launcher100),
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.AppMutationPending, result.Outcome);
        Assert.Empty(process.Started);
        Assert.Equal(0, launcherStore.SaveCount);
    }

    /// <summary>An app activation and a requested launcher transaction cannot coexist or start either process.</summary>
    [Fact]
    public async Task PendingAppActivationWithLauncherTransactionIsRejectedBeforeStartOrSave()
    {
        PendingLauncherActivation pending = PendingLauncherActivation.Create(
            _launcher101,
            _launcher100,
            _launcher100,
            LauncherActivationPhase.Requested);
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending, failed: null));
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);

        LauncherBootstrapResult result = await Create(
            new RecordingAppStateStore(AppStateWithPendingActivation()),
            launcherStore,
            new RecordingLauncherRepository(_launcher100, _launcher101),
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.AppMutationPending, result.Outcome);
        Assert.Empty(process.Started);
        Assert.Equal(0, launcherStore.SaveCount);
    }

    /// <summary>An app filesystem mutation and a requested launcher transaction cannot coexist.</summary>
    [Fact]
    public async Task PendingAppMutationWithLauncherTransactionIsRejectedBeforeStartOrSave()
    {
        PendingLauncherActivation pending = PendingLauncherActivation.Create(
            _launcher101,
            _launcher100,
            _launcher100,
            LauncherActivationPhase.Requested);
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending, failed: null));
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);

        LauncherBootstrapResult result = await Create(
            new RecordingAppStateStore(AppStateWithPendingMutation()),
            launcherStore,
            new RecordingLauncherRepository(_launcher100, _launcher101),
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.AppMutationPending, result.Outcome);
        Assert.Empty(process.Started);
        Assert.Equal(0, launcherStore.SaveCount);
    }

    /// <summary>A new app activation after candidate READY aborts launcher commit at the durable reload.</summary>
    [Fact]
    public async Task AppActivationAfterCandidateReadyLeavesCandidateRecorded()
    {
        var appStore = new RecordingAppStateStore(AppState(_app101, _app100))
        {
            StateAfterFirstLoad = AppStateWithPendingActivation(),
        };
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null));

        LauncherBootstrapResult result = await Create(
            appStore,
            launcherStore,
            new RecordingLauncherRepository(_launcher100, _launcher101),
            new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready))
            .RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.AppMutationPending, result.Outcome);
        Assert.Equal(LauncherActivationPhase.CandidateLaunchRecorded, launcherStore.Current!.Pending!.Phase);
        Assert.Equal(2, launcherStore.SaveCount);
    }

    /// <summary>A new app filesystem mutation after candidate failure blocks rollback journal mutation and start.</summary>
    [Fact]
    public async Task AppMutationAfterCandidateFailureLeavesCandidateRecordedWithoutRollbackStart()
    {
        var appStore = new RecordingAppStateStore(AppState(_app101, _app100))
        {
            StateAfterFirstLoad = AppStateWithPendingMutation(),
        };
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null));
        var process = new RecordingLauncherProcess(
            LauncherProcessStartOutcome.StartFailed,
            LauncherProcessStartOutcome.Ready);

        LauncherBootstrapResult result = await Create(
            appStore,
            launcherStore,
            new RecordingLauncherRepository(_launcher100, _launcher101),
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.AppMutationPending, result.Outcome);
        Assert.Equal([_launcher101], process.Started);
        Assert.Equal(LauncherActivationPhase.CandidateLaunchRecorded, launcherStore.Current!.Pending!.Phase);
        Assert.Equal(2, launcherStore.SaveCount);
    }

    /// <summary>First-launch failure without LKG never scans another directory.</summary>
    [Fact]
    public async Task FirstLaunchFailureWithoutLastKnownGoodNeverScansForFallback()
    {
        var launcherStore = new RecordingLauncherStateStore(load: null);
        var repository = new RecordingLauncherRepository(_launcher100);
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.StartFailed);

        LauncherBootstrapResult result = await Create(
            new RecordingAppStateStore(AppState(_app100)),
            launcherStore,
            repository,
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StartFailed, result.Outcome);
        Assert.Equal([_launcher100], process.Started);
        Assert.Null(launcherStore.Current!.Active);
        Assert.Null(launcherStore.Current.LastKnownGood);
        Assert.Equal(_launcher100, launcherStore.Current.Failed);
        Assert.Null(launcherStore.Current.Pending);
        Assert.Equal(1, repository.VerifyCount);
    }

    /// <summary>Failure to persist the terminal first-launch failure leaves the recorded launch uncertain.</summary>
    [Fact]
    public async Task FirstLaunchFailureSaveFailureKeepsRecordedCandidate()
    {
        var launcherStore = new RecordingLauncherStateStore(load: null)
        {
            FailSaveAt = 3,
        };

        LauncherBootstrapResult result = await Create(
            new RecordingAppStateStore(AppState(_app100)),
            launcherStore,
            new RecordingLauncherRepository(_launcher100),
            new RecordingLauncherProcess(LauncherProcessStartOutcome.StartFailed))
            .RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StateUnavailable, result.Outcome);
        Assert.Equal(LauncherActivationPhase.CandidateLaunchRecorded, launcherStore.Current!.Pending!.Phase);
        Assert.Null(launcherStore.Current.Active);
        Assert.Null(launcherStore.Current.Failed);
    }

    /// <summary>A first Launcher with no fallback must exit before recovery records failure and permits a fresh start.</summary>
    [Theory]
    [InlineData(LauncherActivationPhase.CandidateLaunchRecorded)]
    [InlineData(LauncherActivationPhase.RollbackLaunchRecorded)]
    public async Task RestartWithoutFallbackFailsFirstLauncherOnlyAfterExit(LauncherActivationPhase phase)
    {
        var pending = PendingLauncherActivation.Create(_launcher100, null, null, phase);
        var recorded = LauncherBootstrapState.Create(Root, null, null, pending, failed: null);
        var launcherStore = new RecordingLauncherStateStore(recorded);
        var appStore = new RecordingAppStateStore(AppState(_app100));
        var repository = new RecordingLauncherRepository(_launcher100);
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);
        process.LauncherLifetimeStatuses.Enqueue(ManagedProcessLifetimeStatus.Active);
        process.LauncherLifetimeStatuses.Enqueue(ManagedProcessLifetimeStatus.Unavailable);
        process.LauncherLifetimeStatuses.Enqueue(ManagedProcessLifetimeStatus.Exited);
        var coordinator = Create(appStore, launcherStore, repository, process);

        var active = await coordinator.RunAsync(TestContext.Current.CancellationToken);
        var unavailable = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.TerminationUnconfirmed, active.Outcome);
        Assert.Equal(LauncherBootstrapOutcome.TerminationUnconfirmed, unavailable.Outcome);
        Assert.Same(recorded, launcherStore.Current);
        Assert.Equal(0, launcherStore.SaveCount);

        var recovered = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StartFailed, recovered.Outcome);
        Assert.Equal(_launcher100, recovered.FailedLauncher);
        Assert.Equal(_launcher100, launcherStore.Current!.Failed);
        Assert.Null(launcherStore.Current.Pending);
        Assert.Equal(1, launcherStore.SaveCount);
        Assert.Empty(process.Started);

        var retry = await Create(appStore, launcherStore, repository, process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.Ready, retry.Outcome);
        Assert.Equal(_launcher100, Assert.Single(process.Started));
        Assert.Equal(_launcher100, launcherStore.Current.Active);
        Assert.Null(launcherStore.Current.Failed);
    }

    /// <summary>Rollback record and rollback commit save failures remain at their last durable phase.</summary>
    [Theory]
    [InlineData(3, 1)]
    [InlineData(4, 2)]
    public async Task EveryRollbackStateSaveFailureFailsClosed(
        int failedSave,
        int expectedStarts)
    {
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending: null, failed: null))
        {
            FailSaveAt = failedSave,
        };
        var process = new RecordingLauncherProcess(
            LauncherProcessStartOutcome.StartFailed,
            LauncherProcessStartOutcome.Ready);

        LauncherBootstrapResult result = await Create(
            new RecordingAppStateStore(AppState(_app101, _app100)),
            launcherStore,
            new RecordingLauncherRepository(_launcher101, _launcher100),
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StateUnavailable, result.Outcome);
        Assert.Equal(expectedStarts, process.Started.Count);
        Assert.Equal(
            failedSave == 3
                ? LauncherActivationPhase.CandidateLaunchRecorded
                : LauncherActivationPhase.RollbackLaunchRecorded,
            launcherStore.Current!.Pending!.Phase);
        Assert.Equal(_launcher100, launcherStore.Current.Active);
    }

    /// <summary>A tampered exact fallback remains recorded and is never started.</summary>
    [Fact]
    public async Task TamperedRecordedFallbackIsNeverStarted()
    {
        var pending = PendingLauncherActivation.Create(
            _launcher101,
            _launcher100,
            _launcher100,
            LauncherActivationPhase.CandidateLaunchRecorded);
        var launcherStore = new RecordingLauncherStateStore(
            LauncherBootstrapState.Create(Root, _launcher100, _launcher100, pending, failed: null));
        var repository = new RecordingLauncherRepository(_launcher101, _launcher100);
        repository.Issues[_app100] = InstalledLauncherIssue.Tampered;
        var process = new RecordingLauncherProcess(LauncherProcessStartOutcome.Ready);

        LauncherBootstrapResult result = await Create(
            new RecordingAppStateStore(AppState(_app101, _app100)),
            launcherStore,
            repository,
            process).RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.RollbackUnavailable, result.Outcome);
        Assert.Empty(process.Started);
        Assert.Equal(LauncherActivationPhase.RollbackLaunchRecorded, launcherStore.Current!.Pending!.Phase);
    }
}
