// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Persistence;
using Nvt.Core.Launcher.Setup;
using Nvt.Core.Launcher.Transport;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Coordination;

/// <summary>Compares full synthetic durable state, writer scopes and process traces across both journals.</summary>
public sealed class CoordinationCrashMatrixTests
{
    private static readonly TimeSpan _restartPollInterval = TimeSpan.FromMilliseconds(250);
    private static readonly ManagedAppVersion _current = ManagedAppVersion.Parse("1.0.0");
    private static readonly ManagedAppVersion _candidate = ManagedAppVersion.Parse("1.0.1");
    private static readonly ManagedVersionAdmission _currentAdmission = Admission(_current);
    private static readonly ManagedVersionAdmission _candidateAdmission = Admission(_candidate);
    private static readonly ManagedLauncherIdentity _currentLauncher = Identity(_current, 'a');
    private static readonly ManagedLauncherIdentity _candidateLauncher = Identity(_candidate, 'b');
    private static readonly ManagedLauncherIdentity[] _launchers = [_currentLauncher, _candidateLauncher];
    private static readonly string[][] _plans =
    [
        ["new", "requested", "recordRollback", "rollback", "launcherGuardNew"],
        ["existing", "conflict", "conflict", "conflict", "launcherGuardExisting"],
        ["existing", "conflict", "conflict", "conflict", "launcherGuardExisting"],
        ["existing", "conflict", "conflict", "conflict", "launcherGuardExisting"],
        ["appGuardExisting", "conflict", "recordRollback", "rollback", "dualGuardsExisting"],
        ["conflict", "conflict", "conflict", "conflict", "conflict"],
        ["conflict", "conflict", "conflict", "conflict", "conflict"],
    ];
    private static readonly string[] _applicationRestartTrace =
        [$"acquire:{ManagedLauncherEntryCoordinator.StartupHangGuard.Ticks}", "writer:None", "load:app",
            "lifetime:Application", "save:app:RollbackLaunchRecorded", "inventory:app", "repository:app:1.0.0", "process:app:1.0.0",
            "process:writer:held", "save:app:committed"];
    private static readonly ManagedProcessLifetimeStatus[] _lifetimes =
        [ManagedProcessLifetimeStatus.Active, ManagedProcessLifetimeStatus.Exited, ManagedProcessLifetimeStatus.Unavailable];

    /// <summary>Every valid application/launcher journal pair with every authoritative lifetime observation.</summary>
    public static IEnumerable<object[]> CrossJournalCases()
    {
        for (int app = 0; app < _plans.Length; app++)
        {
            for (int launcher = 0; launcher < _plans[app].Length; launcher++)
            {
                foreach (ManagedProcessLifetimeStatus lifetime in _lifetimes)
                {
                    yield return [app, launcher, lifetime, lifetime, _plans[app][launcher]];
                    if (lifetime != ManagedProcessLifetimeStatus.Exited && _plans[app][launcher] != "conflict")
                    {
                        yield return [app, launcher, ManagedProcessLifetimeStatus.Exited, lifetime, _plans[app][launcher]];
                    }
                }
            }
        }
    }

    /// <summary>Conflicts and unknown lifetimes preserve both complete journals; allowed pairs follow exact writer/start traces.</summary>
    [Theory]
    [MemberData(nameof(CrossJournalCases))]
    public async Task CrossJournalCrashMatrixPreservesCompleteStateAndWriterTrace(
        int appJournal, int launcherJournal, ManagedProcessLifetimeStatus launcherLifetime,
        ManagedProcessLifetimeStatus appLifetime, string plan)
    {
        string root = Path.GetFullPath("synthetic-matrix-root");
        VersionManagerState initialApp = AppState(root, appJournal);
        LauncherBootstrapState initialLauncher = LauncherState(root, launcherJournal);
        using var app = new CoordinationStateStore(initialApp);
        var launcher = new CoordinationLauncherStateStore(app, initialLauncher);
        var process = new TraceLauncherProcess(app) { LauncherLifetime = launcherLifetime, ApplicationLifetime = appLifetime };
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var coordinator = new LauncherBootstrapCoordinator(root, app.StatePath, app, launcher, new TraceLauncherRepository(app, _launchers), process)
        { RestartClock = time };
        Task<LauncherBootstrapResult> runningTask = coordinator.RunAsync(TestContext.Current.CancellationToken).AsTask();

        string acquireWriter = $"acquire:{ManagedLauncherEntryCoordinator.StartupHangGuard.Ticks}";
        var expectedTrace = new List<string> { acquireWriter, "writer:None", "load:app", "load:launcher" };
        if (plan != "conflict")
        {
            expectedTrace.Add("lifetime:Launcher");
            if (launcherLifetime == ManagedProcessLifetimeStatus.Exited)
            {
                expectedTrace.Add("lifetime:Application");
                if (appJournal == 1 && appLifetime == ManagedProcessLifetimeStatus.Active)
                    await AdvanceRestartTimeoutAsync(time, expectedTrace);
            }
        }
        LauncherBootstrapResult result = await runningTask.WaitAsync(SignalWait.DefaultWatchdog, TestContext.Current.CancellationToken);
        if (plan == "conflict" || launcherLifetime != ManagedProcessLifetimeStatus.Exited ||
            appLifetime != ManagedProcessLifetimeStatus.Exited)
        {
            bool mutationPending = plan == "conflict" || (appJournal is 1 or 4 && launcherJournal != 0);
            Assert.Equal(mutationPending ? LauncherBootstrapOutcome.AppMutationPending
                : LauncherBootstrapOutcome.TerminationUnconfirmed, result.Outcome);
            Assert.Null(result.RunningLauncher);
            Assert.Equal(mutationPending ? null : initialLauncher.Pending?.Candidate ?? _currentLauncher, result.FailedLauncher);
            Assert.Equal(CoordinationStateCodec.Encode(initialApp), CoordinationStateCodec.Encode(app.State));
            Assert.Equal(CoordinationStateCodec.Encode(initialLauncher), CoordinationStateCodec.Encode(launcher.State!));
            Assert.Equal(0, app.SaveCount);
            Assert.Equal(0, launcher.SaveCount);
            Assert.Empty(process.Starts);
            Assert.Equal(expectedTrace, app.Trace);
            return;
        }

        bool appGuard = initialApp.PendingActivation?.Phase == VersionActivationPhase.ActiveLaunchRecorded;
        bool launcherGuard = initialLauncher.Pending?.Phase == LauncherActivationPhase.ActiveLaunchRecorded;
        if (appGuard) { expectedTrace.Add("save:app:committed"); }
        if (launcherGuard) { expectedTrace.Add("save:launcher:committed"); }
        bool rollback = plan is "recordRollback" or "rollback";
        bool newCandidate = plan is "new" or "requested" or "launcherGuardNew";
        ManagedLauncherIdentity running = newCandidate ? _candidateLauncher : _currentLauncher;
        if (plan == "recordRollback") { expectedTrace.Add("save:launcher:RollbackLaunchRecorded"); }
        expectedTrace.Add($"repository:launcher:{running.OwnerAppVersion}");
        if (plan is "new" or "launcherGuardNew") { expectedTrace.Add("save:launcher:Requested"); }
        if (newCandidate) { expectedTrace.Add("save:launcher:CandidateLaunchRecorded"); }
        else if (!rollback) { expectedTrace.Add("save:launcher:ActiveLaunchRecorded"); }
        expectedTrace.AddRange(
        [
            $"process:launcher:{running.OwnerAppVersion}", "process:writer:released", acquireWriter,
            "writer:None", "load:app", "load:launcher", "save:launcher:committed",
        ]);
        VersionManagerState expectedApp = appGuard
            ? VersionActivationPolicy.ClearActiveLaunch(initialApp, _current) : initialApp;
        LauncherBootstrapState expectedLauncher = LauncherBootstrapState.Create(root, running, running, null,
            rollback ? _candidateLauncher : null);
        Assert.Equal(rollback ? LauncherBootstrapOutcome.RolledBack : LauncherBootstrapOutcome.Ready, result.Outcome);
        Assert.Equal(running, result.RunningLauncher);
        Assert.Equal(rollback ? _candidateLauncher : null, result.FailedLauncher);
        Assert.Equal(CoordinationStateCodec.Encode(expectedApp), CoordinationStateCodec.Encode(app.State));
        Assert.Equal(CoordinationStateCodec.Encode(expectedLauncher), CoordinationStateCodec.Encode(launcher.State!));
        Assert.Equal(running, Assert.Single(process.Starts));
        Assert.Equal(ManagedLauncherEntryCoordinator.StartupHangGuard, Assert.Single(process.Deadlines));
        Assert.Equal(expectedTrace, app.Trace);
        using VersionManagerWriteLeaseResult released = await FileSystemVersionManagerWriteLease.TryAcquireAsync(
            app.StatePath, TimeSpan.Zero, TestContext.Current.CancellationToken);
        Assert.True(released.HoldsStatePath(app.StatePath));
    }

    private static async Task WaitForRestartPollAsync(ManualTimeProvider time)
    {
        await time.WhenPendingAsync(1, _restartPollInterval, TestContext.Current.CancellationToken)
            .WaitAsync(SignalWait.DefaultWatchdog, TestContext.Current.CancellationToken);
    }

    private static async Task AdvanceRestartTimeoutAsync(ManualTimeProvider time, List<string> expectedTrace)
    {
        for (TimeSpan elapsed = TimeSpan.Zero; elapsed < ManagedProcessTermination.DefaultWaitTimeout; elapsed += _restartPollInterval)
        {
            await WaitForRestartPollAsync(time);
            time.Advance(_restartPollInterval);
            expectedTrace.Add("lifetime:Application");
        }
    }

    /// <summary>A requested restart waits for the departing app and preserves both journals on cancellation.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RequestedRestartWaitsForApplicationExitOrCancellationAsync(bool cancel)
    {
        string root = Path.GetFullPath("synthetic-restart-root");
        VersionManagerState initialApp = AppState(root, 1);
        LauncherBootstrapState initialLauncher = LauncherState(root, 0);
        using var app = new CoordinationStateStore(initialApp);
        var launcher = new CoordinationLauncherStateStore(app, initialLauncher);
        var process = new TraceLauncherProcess(app) { ApplicationLifetime = ManagedProcessLifetimeStatus.Active };
        var time = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var coordinator = new LauncherBootstrapCoordinator(root, app.StatePath, app, launcher,
            new TraceLauncherRepository(app, _launchers), process)
        { RestartClock = time };
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        Task<LauncherBootstrapResult> running = coordinator.RunAsync(cancellation.Token).AsTask();

        await WaitForRestartPollAsync(time);
        Assert.Empty(process.Starts);
        Assert.Equal(0, launcher.SaveCount);
        if (cancel)
        {
            await cancellation.CancelAsync();
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                running.WaitAsync(SignalWait.DefaultWatchdog, TestContext.Current.CancellationToken));
            Assert.Empty(process.Starts);
            Assert.Equal(0, launcher.SaveCount);
        }
        else
        {
            process.ApplicationLifetime = ManagedProcessLifetimeStatus.Exited;
            time.Advance(_restartPollInterval);
            LauncherBootstrapResult result = await running.WaitAsync(SignalWait.DefaultWatchdog, TestContext.Current.CancellationToken);
            Assert.Equal(LauncherBootstrapOutcome.Ready, result.Outcome);
            Assert.Equal(_currentLauncher, Assert.Single(process.Starts));
            Assert.Equal(2, launcher.SaveCount);
        }
        Assert.False(app.HoldsWriter);
        Assert.Equal(0, app.SaveCount);
        Assert.Equal(CoordinationStateCodec.Encode(initialApp), CoordinationStateCodec.Encode(app.State));
        Assert.Equal(CoordinationStateCodec.Encode(initialLauncher), CoordinationStateCodec.Encode(launcher.State!));
    }

    /// <summary>Existing, candidate and rollback launches keep their respective journal transitions.</summary>
    [Theory]
    [InlineData(1, 0, 59, LauncherBootstrapOutcome.Ready)]
    [InlineData(1, 0, 60, LauncherBootstrapOutcome.StartFailed)]
    [InlineData(0, 0, 59, LauncherBootstrapOutcome.Ready)]
    [InlineData(0, 0, 60, LauncherBootstrapOutcome.RolledBack)]
    [InlineData(0, 3, 59, LauncherBootstrapOutcome.RolledBack)]
    [InlineData(0, 3, 60, LauncherBootstrapOutcome.RollbackUnavailable)]
    public async Task LauncherReadyGuardPreservesJournal(
        int appJournal, int launcherJournal, int seconds, LauncherBootstrapOutcome expected)
    {
        string root = Path.GetFullPath("synthetic-launcher-ready");
        VersionManagerState initialApp = AppState(root, appJournal);
        using CoordinationStateStore app = new(initialApp);
        CoordinationLauncherStateStore launcher = new(app, LauncherState(root, launcherJournal));
        TraceLauncherProcess process = new(app);
        process.AtReady = () => process.Outcome = process.Starts.Count == 1 && ReadyExpired(process.Deadlines[0], seconds)
            ? LauncherProcessStartOutcome.ReadyTimeout : LauncherProcessStartOutcome.Ready;
        LauncherBootstrapCoordinator coordinator = new(root, app.StatePath, app, launcher,
            new TraceLauncherRepository(app, _launchers), process);

        LauncherBootstrapResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        LauncherBootstrapState expectedState = expected switch
        {
            LauncherBootstrapOutcome.RollbackUnavailable => LauncherState(root, 3),
            LauncherBootstrapOutcome.RolledBack => LauncherState(root, 3).CommitRollback(),
            LauncherBootstrapOutcome.Ready when appJournal == 0 => LauncherState(root, 2).CommitReady(),
            _ => LauncherState(root, 0),
        };
        Assert.Equal(expected, result.Outcome);
        Assert.Equal(CoordinationStateCodec.Encode(expectedState), CoordinationStateCodec.Encode(launcher.State!));
        Assert.Equal(CoordinationStateCodec.Encode(initialApp), CoordinationStateCodec.Encode(app.State));
    }

    /// <summary>App READY expiry selects the recorded fallback or closes its failed attempt.</summary>
    [Theory]
    [InlineData(1, 59, ManagedLauncherOutcome.Ready)]
    [InlineData(1, 60, ManagedLauncherOutcome.RolledBack)]
    [InlineData(3, 59, ManagedLauncherOutcome.RolledBack)]
    [InlineData(3, 60, ManagedLauncherOutcome.StartFailed)]
    public async Task ApplicationReadyGuardPreservesJournal(int journal, int seconds, ManagedLauncherOutcome expected)
    {
        string root = Path.GetFullPath("synthetic-application-ready");
        using CoordinationStateStore app = new(AppState(root, journal));
        TraceApplicationProcess process = new(app);
        process.AtReady = () => process.Outcome = process.Starts.Count == 1 && ReadyExpired(process.Deadlines[0], seconds)
            ? ManagedProcessStartOutcome.ReadyTimeout : ManagedProcessStartOutcome.Ready;
        ManagedActivationCoordinator coordinator = new(root, app,
            new TraceApplicationRepository(app, CoordinationFixture.Product), process);

        ManagedLauncherResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        VersionManagerState expectedState = expected switch
        {
            ManagedLauncherOutcome.Ready => VersionActivationPolicy.CommitReady(AppState(root, 2), _candidate),
            ManagedLauncherOutcome.RolledBack => VersionActivationPolicy.CommitRollback(AppState(root, 3), _current),
            _ => VersionActivationPolicy.FailActivation(AppState(root, 3), _candidate).State,
        };
        Assert.Equal(expected, result.Outcome);
        Assert.Equal(CoordinationStateCodec.Encode(expectedState), CoordinationStateCodec.Encode(app.State));
    }

    private static bool ReadyExpired(TimeSpan deadline, int seconds)
    {
        ManualTimeProvider time = new(DateTimeOffset.UnixEpoch);
        using CancellationTokenSource expiry = new(deadline, time);
        time.Advance(TimeSpan.FromSeconds(seconds));
        return expiry.IsCancellationRequested;
    }

    /// <summary>Candidate READY followed by a crash leaves the recorded app launch and restarts only the recorded fallback.</summary>
    [Fact]
    public async Task ApplicationReadyCrashBeforeCommitRecoversOnlyRecordedFallback()
    {
        string root = Path.GetFullPath("synthetic-crash-root");
        VersionManagerState initial = AppState(root, 1);
        using var app = new CoordinationStateStore(initial);
        var repository = new TraceApplicationRepository(app, CoordinationFixture.Product);
        var first = new TraceApplicationProcess(app) { AtReady = () => throw new IOException("Synthetic crash after READY.") };
        await Assert.ThrowsAsync<IOException>(() => new ManagedActivationCoordinator(root, app, repository, first)
            .RunAsync(TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(_candidate, Assert.Single(first.Starts));
        Assert.Equal(CoordinationStateCodec.Encode(VersionActivationPolicy.RecordCandidateLaunch(initial)),
            CoordinationStateCodec.Encode(app.State));
        app.Trace.Clear();
        var restarted = new TraceApplicationProcess(app);
        ManagedLauncherResult result = await new ManagedActivationCoordinator(root, app, repository, restarted)
            .RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ManagedLauncherOutcome.RolledBack, result.Outcome);
        Assert.Equal(_current, Assert.Single(restarted.Starts));
        Assert.Null(app.State.PendingActivation);
        Assert.Equal(_candidate, app.State.FailedActivationVersion);
        Assert.All(repository.Leases, lease => Assert.True(lease.Disposed));
        Assert.Equal(_applicationRestartTrace, app.Trace);
    }

    /// <summary>Launcher READY followed by a crash preserves its exact journal for fallback-only recovery.</summary>
    [Fact]
    public async Task LauncherReadyCrashBeforeCommitRecoversOnlyRecordedFallback()
    {
        string root = Path.GetFullPath("synthetic-crash-root");
        using var app = new CoordinationStateStore(AppState(root, 0));
        var launcher = new CoordinationLauncherStateStore(app, LauncherState(root, 0));
        var process = new TraceLauncherProcess(app) { AtReady = () => throw new IOException("Synthetic crash after READY.") };
        await Assert.ThrowsAsync<IOException>(() => new LauncherBootstrapCoordinator(root, app.StatePath, app, launcher,
            new TraceLauncherRepository(app, _launchers), process).RunAsync(TestContext.Current.CancellationToken).AsTask());
        Assert.Equal(_candidateLauncher, Assert.Single(process.Starts));
        Assert.Equal(CoordinationStateCodec.Encode(LauncherState(root, 2)), CoordinationStateCodec.Encode(launcher.State!));
        var restart = new TraceLauncherProcess(app);
        LauncherBootstrapResult recovered = await new LauncherBootstrapCoordinator(root, app.StatePath, app, launcher,
            new TraceLauncherRepository(app, _launchers), restart).RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(LauncherBootstrapOutcome.RolledBack, recovered.Outcome);
        Assert.Equal(_currentLauncher, Assert.Single(restart.Starts));
        Assert.Equal(_candidateLauncher, launcher.State!.Failed);
        Assert.Null(launcher.State.Pending);
    }

    /// <summary>A failed rollback save after clearing the app attempt still identifies the interrupted candidate.</summary>
    [Fact]
    public async Task FailedRollbackSaveAfterAppRecoveryNamesFailedLauncher()
    {
        string root = Path.GetFullPath("synthetic-crash-root");
        VersionManagerState ready = AppState(root, 0);
        VersionManagerState recordedApp = VersionActivationPolicy.RecordActiveLaunch(ready);
        LauncherBootstrapState recordedLauncher = LauncherState(root, 2);
        using var app = new CoordinationStateStore(recordedApp);
        var launcher = new CoordinationLauncherStateStore(app, recordedLauncher) { FailOnSave = 1 };
        var process = new TraceLauncherProcess(app);
        var coordinator = new LauncherBootstrapCoordinator(root, app.StatePath, app, launcher,
            new TraceLauncherRepository(app, _launchers), process);

        LauncherBootstrapResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.StateUnavailable, result.Outcome);
        Assert.Equal(_candidateLauncher, result.FailedLauncher);
        Assert.Null(result.RunningLauncher);
        Assert.Equal(1, app.SaveCount);
        Assert.Equal(1, launcher.SaveCount);
        Assert.Equal(CoordinationStateCodec.Encode(ready), CoordinationStateCodec.Encode(app.State));
        Assert.Equal(CoordinationStateCodec.Encode(recordedLauncher), CoordinationStateCodec.Encode(launcher.State!));
        Assert.Empty(process.Starts);
        Assert.False(app.HoldsWriter);
    }

    /// <summary>Rollback READY with a failed durable commit survives serialization and retries only its recorded fallback.</summary>
    [Fact]
    public async Task LauncherRollbackReadyCommitFailureRemainsJournaledUntilRestart()
    {
        string root = Path.GetFullPath("synthetic-crash-root");
        using var app = new CoordinationStateStore(AppState(root, 0));
        LauncherBootstrapState recorded = LauncherState(root, 3);
        var launcher = new CoordinationLauncherStateStore(app, recorded) { FailOnSave = 1 };
        var first = new TraceLauncherProcess(app);
        LauncherBootstrapResult interrupted = await new LauncherBootstrapCoordinator(root, app.StatePath, app, launcher,
            new TraceLauncherRepository(app, _launchers), first).RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(LauncherBootstrapOutcome.StateUnavailable, interrupted.Outcome);
        Assert.Equal(_candidateLauncher, interrupted.FailedLauncher);
        Assert.Equal(CoordinationStateCodec.Encode(recorded), CoordinationStateCodec.Encode(launcher.State!));
        var restarted = new TraceLauncherProcess(app);
        LauncherBootstrapResult recovered = await new LauncherBootstrapCoordinator(root, app.StatePath, app, launcher,
            new TraceLauncherRepository(app, _launchers), restarted).RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(LauncherBootstrapOutcome.RolledBack, recovered.Outcome);
        Assert.Equal(_currentLauncher, Assert.Single(first.Starts));
        Assert.Equal(_currentLauncher, Assert.Single(restarted.Starts));
        Assert.Null(launcher.State!.Pending);
    }

    /// <summary>After a power cut, two confirmed exits allow recovery and a subsequent ordinary launch.</summary>
    [Fact]
    public async Task DualActiveGuardsClearAfterBothExitsAndAllowAnotherStart()
    {
        string root = Path.GetFullPath("synthetic-guard-root");
        using var app = new CoordinationStateStore(AppState(root, 4));
        var launcher = new CoordinationLauncherStateStore(app, LauncherState(root, 4));
        var process = new TraceLauncherProcess(app);
        var coordinator = new LauncherBootstrapCoordinator(root, app.StatePath, app, launcher,
            new TraceLauncherRepository(app, _launchers), process);

        LauncherBootstrapResult recovered = await coordinator.RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(LauncherBootstrapOutcome.Ready, recovered.Outcome);
        Assert.Null(app.State.PendingActivation);
        Assert.Null(launcher.State!.Pending);

        LauncherBootstrapResult next = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherBootstrapOutcome.Ready, next.Outcome);
        Assert.Equal([_currentLauncher, _currentLauncher], process.Starts);
    }

    /// <summary>A failed guard-clear save preserves the exact app and launcher journals without starting a process.</summary>
    [Theory]
    [InlineData(1, 4, false)]
    [InlineData(2, 4, false)]
    [InlineData(3, 4, false)]
    [InlineData(4, 0, true)]
    [InlineData(4, 4, true)]
    public async Task CrossJournalGuardClearFailurePreservesBothSerializedJournals(int appJournal, int launcherJournal, bool failApp)
    {
        string root = Path.GetFullPath("synthetic-guard-root");
        VersionManagerState initialApp = AppState(root, appJournal);
        LauncherBootstrapState initialLauncher = LauncherState(root, launcherJournal);
        using var app = new CoordinationStateStore(initialApp) { FailOnSave = failApp ? 1 : int.MaxValue };
        var launcher = new CoordinationLauncherStateStore(app, initialLauncher) { FailOnSave = failApp ? int.MaxValue : 1 };
        var process = new TraceLauncherProcess(app);
        LauncherBootstrapResult result = await new LauncherBootstrapCoordinator(root, app.StatePath, app, launcher,
            new TraceLauncherRepository(app, _launchers), process).RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(LauncherBootstrapOutcome.StateUnavailable, result.Outcome);
        Assert.Empty(process.Starts);
        Assert.Equal(CoordinationStateCodec.Encode(initialApp), CoordinationStateCodec.Encode(app.State));
        Assert.Equal(CoordinationStateCodec.Encode(initialLauncher), CoordinationStateCodec.Encode(launcher.State!));
        Assert.Equal(failApp ? 1 : 0, app.SaveCount);
        Assert.Equal(failApp ? 0 : 1, launcher.SaveCount);
    }

    /// <summary>Unavailable app inventory cannot discard either overlapping recovery journal or start a fallback.</summary>
    [Fact]
    public async Task InventoryUnavailablePreservesBothSerializedRecoveryJournals()
    {
        string root = Path.GetFullPath("synthetic-guard-root");
        VersionManagerState recordedApp = AppState(root, 3);
        LauncherBootstrapState recordedLauncher = LauncherState(root, 4);
        using var app = new CoordinationStateStore(recordedApp);
        var launcher = new CoordinationLauncherStateStore(app, recordedLauncher);
        var process = new TraceApplicationProcess(app);
        var repository = new TraceApplicationRepository(app, CoordinationFixture.Product) { InventoryUnavailable = true };
        ManagedLauncherResult result = await new ManagedActivationCoordinator(root, app, repository, process)
            .RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ManagedLauncherOutcome.StateUnavailable, result.Outcome);
        Assert.Empty(process.Starts);
        Assert.Equal(CoordinationStateCodec.Encode(recordedApp), CoordinationStateCodec.Encode(app.State));
        Assert.Equal(CoordinationStateCodec.Encode(recordedLauncher), CoordinationStateCodec.Encode(launcher.State!));
        Assert.Equal(0, app.SaveCount);
        Assert.Equal(0, launcher.SaveCount);
    }

    /// <summary>App rollback READY with a failed commit survives serialization and retries only the recorded fallback.</summary>
    [Fact]
    public async Task ApplicationRollbackReadyCommitFailureRemainsJournaledUntilRestart()
    {
        string root = Path.GetFullPath("synthetic-guard-root");
        VersionManagerState recorded = AppState(root, 3);
        using var app = new CoordinationStateStore(recorded, failOnSave: 1);
        var repository = new TraceApplicationRepository(app, CoordinationFixture.Product);
        var first = new TraceApplicationProcess(app);
        ManagedLauncherResult interrupted = await new ManagedActivationCoordinator(root, app, repository, first)
            .RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ManagedLauncherOutcome.StateUnavailable, interrupted.Outcome);
        Assert.Equal(CoordinationStateCodec.Encode(recorded), CoordinationStateCodec.Encode(app.State));
        var restart = new TraceApplicationProcess(app);
        ManagedLauncherResult recovered = await new ManagedActivationCoordinator(root, app, repository, restart)
            .RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ManagedLauncherOutcome.RolledBack, recovered.Outcome);
        Assert.Equal(_current, Assert.Single(first.Starts));
        Assert.Equal(_current, Assert.Single(restart.Starts));
        Assert.Null(app.State.PendingActivation);
    }

    private static ManagedVersionAdmission Admission(ManagedAppVersion version)
    {
        return new(version, $"admission-{version}", new string('c', 64));
    }

    private static ManagedLauncherIdentity Identity(ManagedAppVersion owner, char hash)
    {
        return ManagedLauncherIdentity.Create(
            CoordinationFixture.Product, 200_000_000, owner, $"admission-{owner}", new string('c', 64), owner, 1,
            CoordinationFixture.Product.LauncherExecutableRelativePath, 123, new string(hash, 64));
    }

    private static VersionManagerState AppState(string root, int journal)
    {
        VersionManagerState state = VersionManagerState.Create(Path.GetFullPath("synthetic-source"), journal == 0 ? _candidate : _current,
            _current, [_currentAdmission, _candidateAdmission], null, null, false, managedRootIdentity: root,
            sourceRegistryState: new VersionSourceRegistryState(7, new string('d', 64), false));
        if (journal is >= 1 and <= 3)
        {
            state = VersionActivationPolicy.BeginActivation(state, _candidate);
            if (journal >= 2) { state = VersionActivationPolicy.RecordCandidateLaunch(state); }
            if (journal == 3) { state = VersionActivationPolicy.RecordRollbackLaunch(state, _candidate).State; }
        }
        else if (journal == 4) { state = VersionActivationPolicy.RecordActiveLaunch(state); }
        else if (journal == 5) { state = state.WithPendingMutation(new(ManagedVersionMutationKind.Install, Admission(ManagedAppVersion.Parse("1.0.2")))); }
        else if (journal == 6) { state = state.WithPendingMutation(new(ManagedVersionMutationKind.Delete, _candidateAdmission)); }
        return state;
    }
    private static LauncherBootstrapState LauncherState(string root, int journal)
    {
        LauncherBootstrapState state = LauncherBootstrapState.Create(root, _currentLauncher, _currentLauncher, null, null);
        if (journal is >= 1 and <= 3)
        {
            state = state.Begin(_candidateLauncher);
            if (journal >= 2) { state = state.RecordCandidateLaunch(); }
            if (journal == 3) { state = state.RecordRollbackLaunch(); }
        }
        else if (journal == 4) { state = state.RecordActiveLaunch(); }
        return state;
    }
}
