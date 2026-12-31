// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Persistence;
using Nvt.Core.Tests.Launcher.Repository;
using Nvt.Core.Tests.Launcher.Verification;
using Nvt.Core.TestSupport;
using Xunit;
using static Nvt.Core.Tests.Launcher.Coordination.ManagedMutationTestSupport;

namespace Nvt.Core.Tests.Launcher.Coordination;

public sealed partial class ManagedMutationCoordinatorTests
{
    /// <summary>Read-only initialization preserves the prepared install without acquiring, saving or recovering.</summary>
    [Fact]
    public async Task ReadOnlyInitializationPreservesPreparedMutationWithoutWriterOrRecovery()
    {
        VersionManagerState initial = State([Admission("0.10.5")], "0.10.5", "0.10.5")
            .WithPendingMutation(new(ManagedVersionMutationKind.Install, Admission("0.10.6")));
        using var store = new MemoryStateStore(initial);
        var repository = new TransactionRepository([.. initial.Admissions, initial.PendingMutation!.Admission]);
        using ManagedMutationCoordinator coordinator = Create(store, repository);
        ManagedMutationSnapshot result = await coordinator.InitializeAsync(TestContext.Current.CancellationToken, isReadOnly: true);
        Assert.Equal(CoordinationStateCodec.Encode(initial), CoordinationStateCodec.Encode(result.State!));
        Assert.Equal(CoordinationStateCodec.Encode(initial), CoordinationStateCodec.Encode(store.State));
        Assert.Equal(0, store.WriteLeaseCount);
        Assert.Equal(0, store.SaveCount);
        Assert.Equal(0, repository.InstallCalls);
        Assert.Equal(0, repository.DeleteCalls);
        Assert.Equal(ManagedVersionAdmissionState.RecoveryCandidate,
            result.Inventory.Find(ManagedAppVersion.Parse("0.10.6"))!.AdmissionState);
    }

    /// <summary>Only READY-qualified initialization waits for the exact physical writer and reloads its final durable state.</summary>
    [Fact]
    public async Task ManagedReadyInitializationWaitsThenReloadsDurableState()
    {
        VersionManagerState initial = State([Admission("0.10.5")], "0.10.5", "0.10.5");
        using var store = new MemoryStateStore(initial);
        using ManagedMutationCoordinator coordinator = Create(store, new TransactionRepository(initial.Admissions));
        using VersionManagerWriteLeaseResult external = await FileSystemVersionManagerWriteLease.TryAcquireAsync(
            store.StatePath, TimeSpan.Zero, TestContext.Current.CancellationToken);
        Assert.True(external.HoldsStatePath(store.StatePath));
        ManagedMutationSnapshot immediate = await coordinator.InitializeAsync(TestContext.Current.CancellationToken);
        Assert.Equal(VersionManagerStateLoadIssue.Unavailable, immediate.StateIssue);
        Assert.Equal(TimeSpan.Zero, store.Waits[0]);
        ManualTimeProvider time = new(DateTimeOffset.UnixEpoch);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource released = new(TaskCreationOptions.RunContinuationsAsynchronously);
        store.LeaseOperations = WriteLeaseOperations.Default with
        {
            TickCount64 = () => time.GetTimestamp() / TimeSpan.TicksPerMillisecond,
            Delay = (_, token) =>
            {
                entered.SetResult();
                return released.Task.WaitAsync(token);
            },
        };
        Task<ManagedMutationSnapshot> waiting = coordinator.InitializeAfterManagedReadyAsync(TestContext.Current.CancellationToken).AsTask();
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        time.Advance(TimeSpan.FromSeconds(61));
        Assert.False(waiting.IsCompleted);
        Assert.DoesNotContain("load:app", store.Trace);
        store.ReplaceState(initial.WithUpdateSource("launcher-committed", sourceRegistryState: null));
        external.Dispose();
        released.SetResult();
        ManagedMutationSnapshot reloaded = await waiting.WaitAsync(TestContext.Current.CancellationToken);
        Assert.Equal("launcher-committed", reloaded.State!.UpdateSource);
        Assert.Equal(Timeout.InfiniteTimeSpan, store.Waits[1]);
        Assert.Equal(0, store.SaveCount);
    }

    /// <summary>Arbitrary, foreign and disposed writer results cannot load or mutate authority.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task NonLiveExactWriterCapabilityFailsClosedBeforeLoad(int kind)
    {
        VersionManagerState initial = State([Admission("0.10.5")], "0.10.5", "0.10.5");
        using var store = new MemoryStateStore(initial);
        using var foreign = new MemoryStateStore(initial);
        VersionManagerWriteLeaseResult result = kind == 0 ? VersionManagerWriteLeaseTestSupport.Acquired()
            : await FileSystemVersionManagerWriteLease.TryAcquireAsync(kind == 1 ? foreign.StatePath : store.StatePath,
                TimeSpan.Zero, TestContext.Current.CancellationToken);
        if (kind == 2) { result.Dispose(); }
        var untrusted = new UntrustedLeaseStore(result);
        using var coordinator = new ManagedMutationCoordinator("managed-root", store.StatePath, untrusted,
            new TransactionRepository(initial.Admissions), new ClearLauncherFence(), new FixedPackageSelection(Catalog("0.10.6")),
            new RetentionPolicy());
        ManagedMutationSnapshot unavailable = await coordinator.InitializeAfterManagedReadyAsync(TestContext.Current.CancellationToken);
        Assert.Equal(VersionManagerStateLoadIssue.Unavailable, unavailable.StateIssue);
        Assert.Equal(0, untrusted.Loads);
        Assert.False(result.HoldsStatePath(kind == 1 ? foreign.StatePath : store.StatePath));
        Assert.Equal(CoordinationStateCodec.Encode(initial), CoordinationStateCodec.Encode(store.State));
    }

    /// <summary>Unavailable complete inventory leaves prepared install and delete journals byte-for-byte intact.</summary>
    [Theory]
    [InlineData(ManagedVersionMutationKind.Install)]
    [InlineData(ManagedVersionMutationKind.Delete)]
    public async Task InventoryUnavailableNeverDropsPreparedMutation(ManagedVersionMutationKind kind)
    {
        VersionManagerState initial = State([Admission("0.10.5"), Admission("0.10.4")], "0.10.5", "0.10.5");
        ManagedVersionAdmission target = kind == ManagedVersionMutationKind.Install ? Admission("0.10.6") : Admission("0.10.4");
        initial = initial.WithPendingMutation(new(kind, target));
        using var store = new MemoryStateStore(initial);
        var repository = new TransactionRepository(initial.Admissions) { InventoryResultOverride = ManagedVersionInventoryReadResult.Unavailable() };
        using ManagedMutationCoordinator coordinator = Create(store, repository);
        ManagedMutationSnapshot unavailable = await coordinator.InitializeAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ManagedVersionInventoryReadIssue.Unavailable, unavailable.InventoryIssue);
        Assert.Equal(CoordinationStateCodec.Encode(initial), CoordinationStateCodec.Encode(unavailable.State!));
        Assert.Equal(CoordinationStateCodec.Encode(initial), CoordinationStateCodec.Encode(store.State));
        Assert.Equal(0, repository.DeleteCalls);
        Assert.Equal(0, repository.InstallCalls);
        Assert.Equal(0, store.SaveCount);
    }

    /// <summary>A launcher journal prevents application mutation recovery without discarding either serialized journal.</summary>
    [Fact]
    public async Task LauncherFencePreservesBothSerializedJournals()
    {
        VersionManagerState initial = State([Admission("0.10.5")], "0.10.5", "0.10.5")
            .WithPendingMutation(new(ManagedVersionMutationKind.Install, Admission("0.10.6")));
        using var store = new MemoryStateStore(initial);
        ManagedLauncherIdentity active = LauncherIdentity(Admission("0.10.5"));
        ManagedLauncherIdentity candidate = LauncherIdentity(Admission("0.10.6"));
        LauncherBootstrapState journal = LauncherBootstrapState.Create(initial.ManagedRootIdentity!, active, active, null, null)
            .Begin(candidate).RecordCandidateLaunch();
        var launcher = new CoordinationLauncherStateStore(store, journal);
        var fence = new TraceFence(store, new(LauncherMutationFenceIssue.None, true, Admission("0.10.5"), Admission("0.10.5"), [Admission("0.10.6")]));
        var repository = new TransactionRepository(initial.Admissions) { InventoryResultOverride = ManagedVersionInventoryReadResult.Unavailable() };
        using ManagedMutationCoordinator coordinator = Create(store, repository, fence);
        ManagedMutationSnapshot result = await coordinator.InitializeAsync(TestContext.Current.CancellationToken);
        Assert.Equal(VersionManagerStateLoadIssue.Unavailable, result.StateIssue);
        Assert.Null(result.State);
        Assert.Equal(CoordinationStateCodec.Encode(initial), CoordinationStateCodec.Encode(store.State));
        Assert.Equal(CoordinationStateCodec.Encode(journal), CoordinationStateCodec.Encode(launcher.State!));
        Assert.Equal(0, repository.InventoryCalls);
        Assert.Equal(0, repository.DeleteCalls);
        Assert.Equal(0, store.SaveCount);
    }

    /// <summary>Fallback consent precedes owner retirement, which precedes prepared delete, filesystem delete and commit.</summary>
    [Fact]
    public async Task FallbackConsentAndRetirementPrecedePreparedDelete()
    {
        VersionManagerState initial = State([Admission("0.10.5"), Admission("0.10.4")], "0.10.5", "0.10.4");
        using var store = new MemoryStateStore(initial);
        var protection = new LauncherMutationProtection(LauncherMutationFenceIssue.None, false, Admission("0.10.5"), Admission("0.10.4"), []);
        var fence = new TraceFence(store, protection);
        var repository = new TransactionRepository(initial.Admissions)
        { BeforeDelete = () => { Assert.True(store.HoldsWriter); store.Trace.Add("repository:delete"); } };
        using ManagedMutationCoordinator coordinator = Create(store, repository, fence);
        VersionDeleteOperationResult blocked = await coordinator.DeleteAsync(ManagedAppVersion.Parse("0.10.4"), false, TestContext.Current.CancellationToken);
        Assert.Equal(VersionDeleteOperationIssue.RollbackConfirmationRequired, blocked.OperationIssue);
        Assert.Equal(0, repository.DeleteCalls);
        Assert.Equal(0, fence.RetireCount);
        Assert.Equal(0, store.SaveCount);
        store.Trace.Clear();
        VersionDeleteOperationResult deleted = await coordinator.DeleteAsync(ManagedAppVersion.Parse("0.10.4"), true, TestContext.Current.CancellationToken);
        Assert.Equal(VersionDeleteOperationIssue.None, deleted.OperationIssue);
        Assert.Equal(1, fence.RetireCount);
        Assert.True(store.Trace.IndexOf("retire:0.10.4") < store.Trace.IndexOf("save:app:Delete"));
        Assert.True(store.Trace.IndexOf("save:app:Delete") < store.Trace.IndexOf("repository:delete"));
        Assert.True(store.Trace.IndexOf("repository:delete") < store.Trace.IndexOf("save:app:committed"));
        Assert.Null(store.State.PendingMutation);
        Assert.Null(store.State.LastKnownGoodVersion);
    }

    /// <summary>The package-selection callback cannot substitute a different requested version.</summary>
    [Fact]
    public async Task PackageSelectionRechecksRequestedVersionBeforeMutation()
    {
        VersionManagerState initial = State([Admission("0.10.5")], "0.10.5", "0.10.5");
        using var store = new MemoryStateStore(initial);
        var repository = new TransactionRepository(initial.Admissions);
        using var coordinator = new ManagedMutationCoordinator("managed-root", store.StatePath, store, repository,
            new ClearLauncherFence(), new WrongVersionSelection(), new RetentionPolicy());
        VersionInstallOperationResult result = await coordinator.InstallAsync(ManagedAppVersion.Parse("0.10.6"), TestContext.Current.CancellationToken);
        Assert.Equal(ManagedVersionInstallIssue.PackageUnavailable, result.Install.Issue);
        Assert.Equal(0, repository.InstallCalls);
        Assert.Equal(0, store.SaveCount);
    }

    /// <summary>Only a version with its own launcher can become the target of the next ordinary startup.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PrepareActivationRequiresSupportedManagedLauncher(bool includeLauncher)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        using var fixture = new RepositoryFixture(PackageFixture.Create(includeLauncher: includeLauncher));
        var candidate = await fixture.SeedInstalledAsync();
        var active = Admission("0.10.5");
        var initial = VersionManagerState.Create(null, active.Version, active.Version, [active, candidate],
            null, null, false, managedRootIdentity: fixture.ManagedRoot);
        using var store = new CoordinationStateStore(initial);
        using var coordinator = ManagedMutationTestFactory.Create(fixture.ManagedRoot, store,
            new FixedPackageSelection(new([])), fixture.Repository);
        var snapshot = await coordinator.InitializeAsync(token, isReadOnly: true);
        Assert.Equal(ManagedVersionIntegrity.Healthy, snapshot.Inventory.Find(candidate.Version)!.Integrity);

        if (includeLauncher)
        {
            await coordinator.PrepareActivationAsync(candidate.Version, token);
            Assert.Equal(candidate.Version, store.State.PendingActivation?.CandidateVersion);
            return;
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => coordinator.PrepareActivationAsync(candidate.Version, token).AsTask());
        Assert.Equal("Activation target has no supported managed launcher.", error.Message);
        Assert.Equal(0, store.SaveCount);
        Assert.Equal(CoordinationStateCodec.Encode(initial), CoordinationStateCodec.Encode(store.State));

        var launcher = LauncherIdentity(active);
        var launcherStore = new CoordinationLauncherStateStore(store,
            LauncherBootstrapState.Create(fixture.ManagedRoot, launcher, launcher, null, null));
        var process = new TraceLauncherProcess(store);
        var bootstrap = new LauncherBootstrapCoordinator(fixture.ManagedRoot, store.StatePath, store, launcherStore,
            new TraceLauncherRepository(store, launcher), process);
        Assert.Equal(LauncherBootstrapOutcome.Ready, (await bootstrap.RunAsync(token)).Outcome);
        Assert.Equal(launcher, Assert.Single(process.Starts));
    }

    /// <summary>Bootstrap preserves the reminder when recovering a mutation and waits for a clear Launcher journal.</summary>
    [Theory]
    [InlineData(ManagedVersionMutationKind.Install, false, false)]
    [InlineData(ManagedVersionMutationKind.Install, true, false)]
    [InlineData(ManagedVersionMutationKind.Delete, true, false)]
    [InlineData(ManagedVersionMutationKind.Delete, false, true)]
    [InlineData(ManagedVersionMutationKind.Install, false, false, ManagedProcessLifetimeStatus.Active)]
    [InlineData(ManagedVersionMutationKind.Install, false, false, ManagedProcessLifetimeStatus.Unavailable)]
    [InlineData(ManagedVersionMutationKind.Install, false, false, ManagedProcessLifetimeStatus.Exited, ManagedProcessLifetimeStatus.Active)]
    [InlineData(ManagedVersionMutationKind.Install, false, false, ManagedProcessLifetimeStatus.Exited, ManagedProcessLifetimeStatus.Unavailable)]
    [InlineData(ManagedVersionMutationKind.Delete, true, false, ManagedProcessLifetimeStatus.Active)]
    [InlineData(ManagedVersionMutationKind.Delete, true, false, ManagedProcessLifetimeStatus.Unavailable)]
    [InlineData(ManagedVersionMutationKind.Delete, true, false, ManagedProcessLifetimeStatus.Exited, ManagedProcessLifetimeStatus.Active)]
    [InlineData(ManagedVersionMutationKind.Delete, true, false, ManagedProcessLifetimeStatus.Exited, ManagedProcessLifetimeStatus.Unavailable)]
    public async Task BootstrapRecoversMutationWithoutChangingRetentionReview(
        ManagedVersionMutationKind kind, bool reviewDue, bool fenced,
        ManagedProcessLifetimeStatus launcherLifetime = ManagedProcessLifetimeStatus.Exited,
        ManagedProcessLifetimeStatus appLifetime = ManagedProcessLifetimeStatus.Exited)
    {
        ManagedVersionAdmission target = Admission("0.10.4");
        bool install = kind == ManagedVersionMutationKind.Install;
        VersionManagerState prepared = (install ? SingleActiveVersionState() : DeleteInitialState())
            .WithRetentionReviewDue(reviewDue)
            .WithPendingMutation(new(kind, target));
        using var store = new MemoryStateStore(prepared);
        ManagedLauncherIdentity active = LauncherIdentity(Admission("0.10.5"));
        string root = prepared.ManagedRootIdentity!;
        LauncherBootstrapState journal = LauncherBootstrapState.Create(root, active, active, null, null);
        var launcher = new CoordinationLauncherStateStore(store, fenced ? journal.Begin(LauncherIdentity(target)) : journal);
        var versions = new TransactionRepository(DeleteInitialState().Admissions);
        var process = new TraceLauncherProcess(store) { LauncherLifetime = launcherLifetime, ApplicationLifetime = appLifetime };
        var bootstrap = new LauncherBootstrapCoordinator(root, store.StatePath, store, launcher,
            new TraceLauncherRepository(store, active), process)
        {
            VersionRepository = versions,
        };

        LauncherBootstrapResult result = await bootstrap.RunAsync(TestContext.Current.CancellationToken);

        bool blocked = fenced || launcherLifetime != ManagedProcessLifetimeStatus.Exited ||
            appLifetime != ManagedProcessLifetimeStatus.Exited;
        VersionManagerState expected = blocked ? prepared
            : (install ? DeleteInitialState() : SingleActiveVersionState()).WithRetentionReviewDue(reviewDue);
        ManagedLauncherIdentity[] expectedStarts = blocked ? [] : [active];
        Assert.Equal(blocked ? LauncherBootstrapOutcome.AppMutationPending : LauncherBootstrapOutcome.Ready, result.Outcome);
        Assert.Equal(CoordinationStateCodec.Encode(expected), CoordinationStateCodec.Encode(store.State));
        Assert.Equal(blocked ? 0 : 1, versions.InventoryCalls);
        Assert.Equal(blocked || install ? 0 : 1, versions.DeleteCalls);
        Assert.Equal(0, versions.InstallCalls);
        Assert.Equal(blocked ? 0 : 1, store.SaveCount);
        Assert.Equal(blocked ? 0 : 2, launcher.SaveCount);
        Assert.Equal(expectedStarts, process.Starts);
    }

    /// <summary>The operation that owns the semaphore can commit and release it after disposal.</summary>
    [Fact]
    public async Task DisposalDuringInstallationLetsTheOwnerFinish()
    {
        using var store = new MemoryStateStore(SingleActiveVersionState());
        var repository = new TransactionRepository(store.State.Admissions);
        using ManagedMutationCoordinator coordinator = Create(store, repository);
        repository.BeforeInstall = coordinator.Dispose;

        VersionInstallOperationResult result = await coordinator.InstallAsync(
            ManagedAppVersion.Parse("0.10.6"), TestContext.Current.CancellationToken);

        Assert.True(result.Install.IsSuccess);
        Assert.Null(store.State.PendingMutation);
        Assert.False(store.HoldsWriter);
    }

    /// <summary>A cancelled prepared deletion finishes under its original writer before cancellation escapes.</summary>
    [Fact]
    public async Task PreparedDeleteCancellationReconcilesImmediately()
    {
        using var store = new MemoryStateStore(DeleteInitialState());
        using CancellationTokenSource cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var failure = new OperationCanceledException(cancellation.Token);
        var repository = new TransactionRepository(store.State.Admissions);
        repository.BeforeDelete = () =>
        {
            Assert.True(store.HoldsWriter);
            Assert.Equal(ManagedVersionMutationKind.Delete, store.State.PendingMutation?.Kind);
            repository.BeforeDelete = null;
            cancellation.Cancel();
            throw failure;
        };
        var fence = new TraceFence(store, new(LauncherMutationFenceIssue.None, false, null, null, []));
        using ManagedMutationCoordinator coordinator = Create(store, repository, fence);

        Assert.Same(failure, await Assert.ThrowsAsync<OperationCanceledException>(() =>
            coordinator.DeleteAsync(ManagedAppVersion.Parse("0.10.4"), false, cancellation.Token).AsTask()));

        Assert.True(store.Trace.LastIndexOf("fence:load") > store.Trace.IndexOf("save:app:Delete"));
        Assert.Equal(1, repository.DeleteCalls);
        Assert.Equal(1, store.WriteLeaseCount);
        Assert.Equal(2, store.SaveCount);
        Assert.False(store.HoldsWriter);
        Assert.Equal(CoordinationStateCodec.Encode(SingleActiveVersionState()), CoordinationStateCodec.Encode(store.State));
    }

    /// <summary>Cancellation before promotion clears the prepared journal under the original writer.</summary>
    [Fact]
    public async Task PreparedInstallCancellationClearsJournalImmediately()
    {
        VersionManagerState initial = SingleActiveVersionState();
        using var store = new MemoryStateStore(initial);

        await CancelBeforePromotionAsync(store);

        Assert.Equal(2, store.SaveCount);
        Assert.True(store.Trace.LastIndexOf("fence:load") > store.Trace.IndexOf("save:app:Install"));
        Assert.Equal(CoordinationStateCodec.Encode(initial), CoordinationStateCodec.Encode(store.State));
    }

    /// <summary>A failed recovery save leaves the prepared install for a later writable reload.</summary>
    [Fact]
    public async Task PreparedInstallCancellationKeepsJournalWhenRecoverySaveFails()
    {
        using var store = new FailingStateStore(SingleActiveVersionState(), failOnSave: 2);

        await CancelBeforePromotionAsync(store);

        Assert.Equal(2, store.SaveCount);
        Assert.Equal(ManagedVersionMutationKind.Install, store.State.PendingMutation?.Kind);
    }

    /// <summary>An I/O error during recovery must not replace the install cancellation.</summary>
    [Fact]
    public async Task PreparedInstallCancellationKeepsJournalOnRecoveryReadError()
    {
        using var store = new MemoryStateStore(SingleActiveVersionState());
        store.BeforeSave = _ => store.BeforeLoad = () =>
        {
            Assert.True(store.HoldsWriter);
            store.Trace.Add("recovery:read");
            throw new IOException("Injected recovery read failure.");
        };

        await CancelBeforePromotionAsync(store);

        Assert.Contains("recovery:read", store.Trace);
        Assert.Equal(ManagedVersionMutationKind.Install, store.State.PendingMutation?.Kind);
    }

    /// <summary>Cancellation at commit admits the healthy promoted version and still reaches the caller.</summary>
    [Fact]
    public async Task InstallCancellationAfterPromotionAdmitsHealthyVersion()
    {
        VersionManagerState initial = SingleActiveVersionState();
        using var store = new MemoryStateStore(initial);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var failure = new TaskCanceledException("Cancelled at commit.", null, cancellation.Token);
        var repository = new TransactionRepository(initial.Admissions)
        {
            BeforeInstall = () => store.BeforeSave = CancelCommit,
        };
        using ManagedMutationCoordinator coordinator = Create(store, repository);
        ManagedAppVersion version = ManagedAppVersion.Parse("0.10.6");
        ManagedMutationSnapshot? published = null;
        coordinator.ObserveExperienceSnapshot = (snapshot, _, _) => published = snapshot;

        Assert.Same(failure, await Assert.ThrowsAsync<TaskCanceledException>(
            () => coordinator.InstallAsync(version, cancellation.Token).AsTask()));

        VersionManagerState committed = store.State;
        Assert.Null(committed.PendingMutation);
        Assert.Contains(committed.Admissions, admission => admission.Version == version);
        Assert.Equal(ManagedVersionAdmissionState.Admitted, published!.Inventory.Find(version)?.AdmissionState);
        Assert.Equal(1, repository.InstallCalls);
        Assert.Equal(1, store.WriteLeaseCount);
        Assert.False(store.HoldsWriter);

        void CancelCommit(VersionManagerState state)
        {
            store.BeforeSave = null;
            Assert.Null(state.PendingMutation);
            cancellation.Cancel();
            throw failure;
        }
    }

    private static async Task CancelBeforePromotionAsync(CoordinationStateStore store)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var failure = new OperationCanceledException(cancellation.Token);
        var repository = new TransactionRepository(store.State.Admissions)
        {
            BeforeInstall = () =>
            {
                Assert.True(store.HoldsWriter);
                cancellation.Cancel();
                throw failure;
            },
        };
        var fence = new TraceFence(store, new(LauncherMutationFenceIssue.None, false, null, null, []));
        using ManagedMutationCoordinator coordinator = Create(store, repository, fence);

        Assert.Same(failure, await Assert.ThrowsAsync<OperationCanceledException>(
            () => coordinator.InstallAsync(ManagedAppVersion.Parse("0.10.6"), cancellation.Token).AsTask()));
        Assert.Equal(1, store.WriteLeaseCount);
        Assert.False(store.HoldsWriter);
    }

    private static ManagedMutationCoordinator Create(CoordinationStateStore store, IManagedVersionRepository repository, ILauncherMutationFence? fence = null)
        => ManagedMutationTestFactory.Create("managed-root", store,
            new FixedPackageSelection(Catalog("0.10.6")), repository, fence);
    private sealed class UntrustedLeaseStore(VersionManagerWriteLeaseResult result) : IVersionManagerStateStore
    {
        internal int Loads { get; private set; }
        public ValueTask<VersionManagerWriteLeaseResult> TryAcquireWriteLeaseAsync(TimeSpan waitTimeout, CancellationToken cancellationToken)
            => ValueTask.FromResult(result);
        public ValueTask<VersionManagerStateLoadResult> LoadAsync(CancellationToken cancellationToken)
        { Loads++; throw new InvalidOperationException("Untrusted capability must not load."); }
        public ValueTask SaveAsync(VersionManagerState state, CancellationToken cancellationToken) => throw new InvalidOperationException();
    }
    private sealed class WrongVersionSelection : IManagedPackageSelection
    {
        public ValueTask<UpdateCatalogVersionSnapshot?> SelectPackageAsync(VersionManagerState state, ManagedAppVersion version, CancellationToken cancellationToken)
            => ValueTask.FromResult<UpdateCatalogVersionSnapshot?>(Catalog("0.10.7").Versions[0]);
    }
    private sealed class TraceFence(CoordinationStateStore store, LauncherMutationProtection protection) : ILauncherMutationFence
    {
        internal int RetireCount { get; private set; }
        public ValueTask<LauncherMutationProtection> LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Assert.True(store.HoldsWriter);
            store.Trace.Add("fence:load");
            return ValueTask.FromResult(protection);
        }
        public ValueTask<LauncherMutationFenceIssue> RetireLastKnownGoodOwnerAsync(ManagedVersionAdmission expectedOwner, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Assert.True(store.HoldsWriter);
            Assert.Equal(protection.LastKnownGoodOwner, expectedOwner);
            RetireCount++;
            store.Trace.Add($"retire:{expectedOwner.Version}");
            protection = protection with { LastKnownGoodOwner = protection.ActiveOwner };
            return ValueTask.FromResult(LauncherMutationFenceIssue.None);
        }
    }
}
