// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Integration;
using Nvt.Core.Launcher.Persistence;
using Nvt.Core.TestSupport;
using Xunit;
using static Nvt.Core.Tests.Launcher.Integration.VersionManagementExperienceTestSupport;
using VersionDeleteOperationResult = Nvt.Core.Launcher.Integration.VersionDeleteOperationResult;
using VersionInstallOperationResult = Nvt.Core.Launcher.Integration.VersionInstallOperationResult;

namespace Nvt.Core.Tests.Launcher.Integration;

/// <summary>Checks mutation publication against the observations made by each operation.</summary>
public sealed class VersionManagementExperiencePublicationTests
{
    /// <summary>A stopped delete returns its recheck while the next source check uses the last published inventory.</summary>
    [Theory]
    [InlineData("policy", VersionDeleteOperationIssue.PolicyBlocked)]
    [InlineData("confirmation", VersionDeleteOperationIssue.RollbackConfirmationRequired)]
    [InlineData("retire", VersionDeleteOperationIssue.StateUnavailable)]
    [InlineData("save", VersionDeleteOperationIssue.StateUnavailable)]
    public async Task StoppedDeleteReturnsSecondInventoryWithoutPublishingIt(string stop, VersionDeleteOperationIssue issue)
    {
        var active = Admission("0.10.5");
        var rollback = Admission("0.10.4");
        using var store = new MemoryStateStore(State([active, rollback], "0.10.5", "0.10.4"));
        if (stop == "save") { store.FailOnSave = 1; }
        var repository = new DamageOnSecondInventoryRepository();
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            active.Version, "managed-root", store, new FixedCatalogSource(Catalog("0.10.6")), repository,
            sourceRegistry: null, launcherFence: stop == "retire" ? new DenyingMutationFence(rollback) : null);

        VersionDeleteOperationResult deleted = await experience.DeleteAsync(
            stop == "policy" ? active.Version : rollback.Version, stop is "retire" or "save", TestContext.Current.CancellationToken);
        VersionManagementSnapshot checkedSnapshot = await experience.CheckAsync(
            false, TestContext.Current.CancellationToken);

        Assert.Equal(issue, deleted.OperationIssue);
        Assert.Equal(stop == "save" ? 1 : 0, store.SaveCount);
        Assert.Equal(2, repository.InventoryCount);
        Assert.Equal(ManagedVersionIntegrity.Damaged, deleted.Snapshot.Inventory.Find(rollback.Version)!.Integrity);
        Assert.Equal(ManagedVersionIntegrity.Healthy, checkedSnapshot.Inventory.Find(rollback.Version)!.Integrity);
    }

    /// <summary>Operations that cannot reload must retain an earlier failed registry commit's unavailable state.</summary>
    [Theory]
    [InlineData("initialize")]
    [InlineData("delete")]
    [InlineData("install")]
    [InlineData("retention")]
    [InlineData("activation")]
    [InlineData("cancel")]
    public async Task BusyOperationAfterRegistrySaveFailureKeepsUnavailableState(string operation)
    {
        string latest = SourcePath("publication-save-failure");
        using var store = new FailingStateStore(Initial(), failOnSave: 1);
        var registry = new SequenceRegistrySource(
            Registry(1, FirstRegistryDigest, (latest, UpdateSourceRegistryEntryStatus.Latest)));
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"), "managed-root", store,
            new PathCatalogSource((latest, new(Catalog("0.10.6"), UpdateCatalogLoadIssue.None))),
            new HealthyRepository(), registry);
        VersionManagementSnapshot failed = await experience.CheckAsync(false, TestContext.Current.CancellationToken);
        Assert.Equal(VersionManagerStateLoadIssue.Unavailable, failed.StateIssue);
        Assert.Equal(ManagedVersionInventoryReadIssue.Unavailable, failed.InventoryIssue);
        Assert.Equal(UpdateSourceRegistryIssue.StateUnavailable, failed.RegistryIssue);
        using VersionManagerWriteLeaseResult writer = await store.TryAcquireWriteLeaseAsync(
            TimeSpan.Zero, TestContext.Current.CancellationToken);
        Assert.True(writer.IsAcquired);

        await RunBusyOperationAsync(experience, operation, TestContext.Current.CancellationToken);
        VersionManagementSnapshot checkedSnapshot = await experience.CheckAsync(false, TestContext.Current.CancellationToken);

        Assert.Equal(VersionManagerStateLoadIssue.Unavailable, checkedSnapshot.StateIssue);
        Assert.Equal(ManagedVersionInventoryReadIssue.Unavailable, checkedSnapshot.InventoryIssue);
        Assert.Equal(VersionRegistryStatus.Unavailable, checkedSnapshot.RegistryStatus);
        Assert.Equal(UpdateSourceRegistryIssue.StateUnavailable, checkedSnapshot.RegistryIssue);
        Assert.Null(checkedSnapshot.Catalog);
        Assert.Null(checkedSnapshot.VerifiedCandidate);
        Assert.Equal(2, registry.LoadCount);
        Assert.Equal(2, store.LoadCount);
        Assert.Equal(1, store.SaveCount);
    }

    /// <summary>Initialization preserves the prior captured before I/O even if discovery completes during that I/O.</summary>
    [Fact]
    public async Task ReloadUsesPriorCapturedBeforeConcurrentCheckCompletion()
    {
        using var store = new GatedReloadStore(Initial());
        var catalogs = new GatedCheckCatalog(Catalog("0.10.6"));
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"), "managed-root", store, catalogs, new HealthyRepository());

        (VersionManagementSnapshot completed, VersionManagementSnapshot reloaded) =
            await CompleteCheckDuringReloadAsync(experience, store, catalogs);

        Assert.NotNull(completed.Catalog);
        Assert.NotNull(completed.VerifiedCandidate);
        Assert.True(completed.ShouldPromptForUpdate);
        Assert.Null(reloaded.Catalog);
        Assert.Null(reloaded.VerifiedCandidate);
        Assert.Equal(VersionSourceStatus.Checking, reloaded.SourceStatus);
        Assert.Equal(1, reloaded.Generation);
        Assert.False(reloaded.ShouldPromptForUpdate);
        VersionManagementSnapshot repeated = await experience.CheckAsync(true, TestContext.Current.CancellationToken);
        Assert.NotNull(repeated.VerifiedCandidate);
        Assert.False(repeated.ShouldPromptForUpdate);
        Assert.Equal(2, repeated.Generation);
    }

    /// <summary>The offered package stays installable without a second discovery or prompt.</summary>
    [Fact]
    public async Task ReloadKeepsUpdateOfferedDuringInventoryRead()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        using var store = new GatedReloadStore(Initial());
        var catalogs = new GatedCheckCatalog(Catalog("0.10.6"));
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"), "managed-root", store, catalogs, new HealthyRepository());

        (VersionManagementSnapshot completed, VersionManagementSnapshot reloaded) =
            await CompleteCheckDuringReloadAsync(experience, store, catalogs);
        VersionManagementSnapshot current = await experience.ResumeRegistryAsync(token);
        VersionInstallOperationResult installed = await experience.InstallAsync(completed.VerifiedCandidate!.Version, token);

        Assert.True(completed.ShouldPromptForUpdate);
        Assert.Same(completed.Catalog, current.Catalog);
        Assert.Same(completed.VerifiedCandidate, current.VerifiedCandidate);
        Assert.Same(reloaded.Inventory, current.Inventory);
        Assert.True(installed.Install.IsSuccess);
    }

    /// <summary>Saving the cancelled handoff must keep a check that finished after the reload.</summary>
    [Fact]
    public async Task CancellingActivationReturnsCheckCompletedDuringSave()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        VersionManagerState initial = State([Admission("0.10.5"), Admission("0.10.4")], "0.10.5", "0.10.5");
        using var store = new MemoryStateStore(
            VersionActivationPolicy.BeginActivation(initial, ManagedAppVersion.Parse("0.10.4")));
        var catalogs = new GatedCheckCatalog(Catalog("0.10.6"));
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"), "managed-root", store, catalogs, new HealthyRepository());
        Task<VersionManagementSnapshot> checking = experience.CheckAsync(true, token).AsTask();
        await catalogs.Started.WaitAsync(token);
        store.BeforeSave = () =>
        {
            catalogs.Release.Set();
            TaskBlock.UntilComplete(SignalWait.WaitAsync(checking, "check during save", cancellationToken: token));
        };

        VersionManagementSnapshot cancelled = await experience.CancelPendingActivationAsync(token);
        VersionManagementSnapshot completed = await checking;

        Assert.Null(cancelled.State!.PendingActivation);
        Assert.Equal(VersionSourceStatus.Connected, cancelled.SourceStatus);
        Assert.Equal(completed.Generation, cancelled.Generation);
        Assert.Same(completed.Catalog, cancelled.Catalog);
        Assert.True(cancelled.ShouldPromptForUpdate);
    }

    /// <summary>A cancellation after the saved withdrawal must not leave the old request published.</summary>
    [Fact]
    public async Task CancellingTheInventoryAfterASavedWithdrawalDropsTheOldRequest()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        VersionManagerState initial = State([Admission("0.10.5"), Admission("0.10.4")], "0.10.5", "0.10.5");
        using var store = new MemoryStateStore(
            VersionActivationPolicy.BeginActivation(initial, ManagedAppVersion.Parse("0.10.4")));
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(token);
        var repository = new CancelInventoryRepository(caller);
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"), "managed-root", store,
            new GatedCheckCatalog(Catalog("0.10.6")), repository);
        _ = await experience.InitializeAsync(token);
        store.BeforeSave = () => repository.Armed = true;

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => experience.CancelPendingActivationAsync(caller.Token).AsTask());
        VersionManagementSnapshot after = await experience.ResumeRegistryAsync(token);

        Assert.Null(store.State!.PendingActivation);
        Assert.Null(after.State!.PendingActivation);
    }

    /// <summary>The original check publishes the inventory reloaded while its catalog was pending.</summary>
    [Fact]
    public async Task CheckCompletingAfterReloadKeepsNewlyInstalledVersion()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        using var store = new MemoryStateStore(Initial());
        var catalogs = new GatedCheckCatalog(Catalog("0.10.7"));
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"), "managed-root", store, catalogs, new HealthyRepository());
        Task<VersionManagementSnapshot> checking = experience.CheckAsync(true, token).AsTask();
        await catalogs.Started.WaitAsync(token);
        store.ReplaceState(State([Admission("0.10.5"), Admission("0.10.6")], "0.10.5", "0.10.5"));

        VersionManagementSnapshot reloaded = await experience.InitializeAsync(token, isReadOnly: true);
        catalogs.Release.Set();
        VersionManagementSnapshot completed = await checking;

        Assert.Equal(VersionSourceStatus.Checking, reloaded.SourceStatus);
        Assert.Equal(VersionSourceStatus.Connected, completed.SourceStatus);
        Assert.True(completed.ShouldPromptForUpdate);
        Assert.Same(reloaded.Inventory, completed.Inventory);
        Assert.Equal(2, completed.Inventory.HealthyCount);
        Assert.NotNull(completed.Inventory.Find(ManagedAppVersion.Parse("0.10.6")));
    }

    private static async Task<(VersionManagementSnapshot Completed, VersionManagementSnapshot Reloaded)>
        CompleteCheckDuringReloadAsync(VersionManagementExperience experience, GatedReloadStore store, GatedCheckCatalog catalogs)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        Task<VersionManagementSnapshot> checking = experience.CheckAsync(true, token).AsTask();
        await catalogs.Started.WaitAsync(token);
        Task<VersionManagementSnapshot> initializing = experience.InitializeAsync(token, isReadOnly: true).AsTask();
        try
        {
            await store.Started.Task.WaitAsync(SignalWait.DefaultWatchdog, token);
            catalogs.Release.Set();
            await SignalWait.WaitAsync(checking, "check during reload", cancellationToken: token);
        }
        finally
        {
            catalogs.Release.Set();
            _ = store.Release.TrySetResult();
        }
        return (await checking, await initializing);
    }

    /// <summary>A failure before the first snapshot is available survives release and the gate can be acquired again.</summary>
    [Fact]
    public async Task FailureWithoutPublishedSnapshotPreservesOriginalExceptionAndReleasesGate()
    {
        var expected = new IOException("Injected reload failure before publication.");
        using var store = new MemoryStateStore(Initial())
        {
            BeforeLoad = () => throw expected,
        };
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"), "managed-root", store,
            new FixedCatalogSource(Catalog("0.10.6")), new HealthyRepository());

        IOException observed = await Assert.ThrowsAsync<IOException>(() => experience.PrepareActivationAsync(
            ManagedAppVersion.Parse("0.10.5"), TestContext.Current.CancellationToken).AsTask());

        Assert.Same(expected, observed);
        Assert.False(store.HoldsWriter);
        store.BeforeLoad = null;
        VersionManagementSnapshot recovered = await experience.InitializeAsync(TestContext.Current.CancellationToken);
        Assert.Equal(VersionManagerStateLoadIssue.None, recovered.StateIssue);
        Assert.Single(recovered.Inventory.Versions);
    }

    /// <summary>A reload failure after initialization reaches the release hook and still surfaces unchanged.</summary>
    [Fact]
    public async Task ReloadFailureAfterInitializationPreservesOriginalExceptionAndReleasesGate()
    {
        var expected = new IOException("Injected reload failure after initialization.");
        using var store = new MemoryStateStore(Initial());
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"), "managed-root", store,
            new FixedCatalogSource(Catalog("0.10.6")), new HealthyRepository());
        _ = await experience.InitializeAsync(TestContext.Current.CancellationToken);
        store.BeforeLoad = () => throw expected;

        IOException observed = await Assert.ThrowsAsync<IOException>(() => experience.PrepareActivationAsync(
            ManagedAppVersion.Parse("0.10.5"), TestContext.Current.CancellationToken).AsTask());

        Assert.Same(expected, observed);
        Assert.False(store.HoldsWriter);
        store.BeforeLoad = null;
        VersionManagementSnapshot recovered = await experience.InitializeAsync(TestContext.Current.CancellationToken);
        Assert.Equal(VersionManagerStateLoadIssue.None, recovered.StateIssue);
    }

    /// <summary>A repository failure after the observed reload projects its snapshot and still surfaces unchanged.</summary>
    [Fact]
    public async Task FailureAfterObservedReloadPreservesOriginalExceptionAndReleasesGate()
    {
        var expected = new IOException("Injected delete failure after the reload.");
        using var store = new MemoryStateStore(State([Admission("0.10.4"), Admission("0.10.5")], "0.10.5", "0.10.5"));
        var repository = new ThrowingDeleteRepository(expected);
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"), "managed-root", store,
            new FixedCatalogSource(Catalog("0.10.6")), repository);
        _ = await experience.InitializeAsync(TestContext.Current.CancellationToken);

        IOException observed = await Assert.ThrowsAsync<IOException>(() => experience.DeleteAsync(
            ManagedAppVersion.Parse("0.10.4"), false, TestContext.Current.CancellationToken).AsTask());

        Assert.Same(expected, observed);
        Assert.Equal(1, repository.DeleteCount);
        Assert.False(store.HoldsWriter);
        VersionManagementSnapshot recovered = await experience.InitializeAsync(TestContext.Current.CancellationToken);
        Assert.Equal(VersionManagerStateLoadIssue.None, recovered.StateIssue);
        Assert.Equal(2, repository.DeleteCount);
        Assert.Equal(ManagedAppVersion.Parse("0.10.5"), Assert.Single(recovered.Inventory.Versions).Version);
    }

    private static VersionManagerState Initial() => State([Admission("0.10.5")], "0.10.5", "0.10.5");

    private static async Task RunBusyOperationAsync(
        VersionManagementExperience experience, string operation, CancellationToken cancellationToken)
    {
        ManagedAppVersion version = ManagedAppVersion.Parse("0.10.6");
        switch (operation)
        {
            case "initialize":
                _ = await experience.InitializeAsync(cancellationToken);
                break;
            case "delete":
                _ = await experience.DeleteAsync(version, false, cancellationToken);
                break;
            case "install":
                _ = await experience.InstallAsync(version, cancellationToken);
                break;
            case "retention":
                _ = await experience.AcknowledgeRetentionReviewAsync(cancellationToken);
                break;
            case "activation":
                InvalidOperationException activation = await Assert.ThrowsAsync<InvalidOperationException>(
                    () => experience.PrepareActivationAsync(version, cancellationToken).AsTask());
                Assert.Equal("Another version-management writer is active.", activation.Message);
                break;
            case "cancel":
                InvalidOperationException cancel = await Assert.ThrowsAsync<InvalidOperationException>(
                    () => experience.CancelPendingActivationAsync(cancellationToken).AsTask());
                Assert.Equal("Another version-management writer is active.", cancel.Message);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }

    private sealed class GatedCheckCatalog(UpdateCatalogSnapshot catalog) : IRootCatalogSourceTestDouble
    {
        // Guard: Interlocked selects the first check; Started/Release order its completion.
        private int _loads;
        internal SignalWait Started { get; } = new("catalog read");
        internal SignalWait Release { get; } = new("release catalog read");

        public async ValueTask<UpdateCatalogLoadResult> LoadAsync(string sourceRoot, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _loads) == 1)
            {
                Started.Set();
                await Release.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            return new(catalog, UpdateCatalogLoadIssue.None, new(1, CatalogContentDigest));
        }
    }

    private sealed class ThrowingDeleteRepository(Exception failure) : IManagedVersionRepository
    {
        // Guard: the experience's coordinator serializes calls to the mutable repository double.
        private readonly HealthyRepository _inner = new();
        // Guard: Interlocked/Volatile protects the delete count and its observation by the test.
        private int _deletes;
        internal int DeleteCount => Volatile.Read(ref _deletes);

        public ValueTask<ManagedPackageVerificationResult> VerifyPackageAsync(
            string sourceRoot, UpdateCatalogVersionSnapshot package, CancellationToken cancellationToken) =>
            _inner.VerifyPackageAsync(sourceRoot, package, cancellationToken);

        public ValueTask<ManagedVersionInstallResult> InstallAsync(string managedRoot, string sourceRoot,
            UpdateCatalogVersionSnapshot package, CancellationToken cancellationToken) =>
            _inner.InstallAsync(managedRoot, sourceRoot, package, cancellationToken);

        public ValueTask<ManagedVersionInventoryReadResult> InventoryAsync(string managedRoot,
            IReadOnlyList<ManagedVersionAdmission> admissions, ManagedAppVersion? activeVersion,
            ManagedAppVersion? lastKnownGoodVersion, ManagedAppVersion? failedActivationVersion,
            CancellationToken cancellationToken) =>
            _inner.InventoryAsync(
                managedRoot, admissions, activeVersion, lastKnownGoodVersion, failedActivationVersion, cancellationToken);

        public ValueTask<ManagedVersionDeleteIssue> DeleteAsync(string managedRoot,
            ManagedVersionAdmission admission, ManagedAppVersion? activeVersion, CancellationToken cancellationToken)
        {
            // Only the first call fails: the journalled delete is retried by the recovery that follows.
            return Interlocked.Increment(ref _deletes) == 1
                ? throw failure
                : ValueTask.FromResult(ManagedVersionDeleteIssue.None);
        }
    }

    private sealed class CancelInventoryRepository(CancellationTokenSource caller) : IManagedVersionRepository
    {
        private readonly HealthyRepository _inner = new();
        // Guard: the save hook sets the flag on the same serialized mutation that reads it.
        internal bool Armed { get; set; }

        public ValueTask<ManagedPackageVerificationResult> VerifyPackageAsync(
            string sourceRoot, UpdateCatalogVersionSnapshot package, CancellationToken cancellationToken) =>
            _inner.VerifyPackageAsync(sourceRoot, package, cancellationToken);

        public ValueTask<ManagedVersionInstallResult> InstallAsync(string managedRoot, string sourceRoot,
            UpdateCatalogVersionSnapshot package, CancellationToken cancellationToken) =>
            _inner.InstallAsync(managedRoot, sourceRoot, package, cancellationToken);

        public async ValueTask<ManagedVersionInventoryReadResult> InventoryAsync(string managedRoot,
            IReadOnlyList<ManagedVersionAdmission> admissions, ManagedAppVersion? activeVersion,
            ManagedAppVersion? lastKnownGoodVersion, ManagedAppVersion? failedActivationVersion,
            CancellationToken cancellationToken)
        {
            if (Armed)
            {
                await caller.CancelAsync().ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
            }
            return await _inner.InventoryAsync(
                managedRoot, admissions, activeVersion, lastKnownGoodVersion, failedActivationVersion, cancellationToken);
        }

        public ValueTask<ManagedVersionDeleteIssue> DeleteAsync(string managedRoot,
            ManagedVersionAdmission admission, ManagedAppVersion? activeVersion, CancellationToken cancellationToken) =>
            _inner.DeleteAsync(managedRoot, admission, activeVersion, cancellationToken);
    }

    private sealed class DamageOnSecondInventoryRepository : IManagedVersionRepository
    {
        // Guard: the experience's coordinator serializes calls to the mutable repository double.
        private readonly HealthyRepository _inner = new();
        // Guard: Interlocked/Volatile protects the inventory sequence and its observation by the test.
        private int _reads;
        internal int InventoryCount => Volatile.Read(ref _reads);

        public ValueTask<ManagedPackageVerificationResult> VerifyPackageAsync(
            string sourceRoot, UpdateCatalogVersionSnapshot package, CancellationToken cancellationToken) =>
            _inner.VerifyPackageAsync(sourceRoot, package, cancellationToken);

        public ValueTask<ManagedVersionInstallResult> InstallAsync(string managedRoot, string sourceRoot,
            UpdateCatalogVersionSnapshot package, CancellationToken cancellationToken) =>
            _inner.InstallAsync(managedRoot, sourceRoot, package, cancellationToken);

        public async ValueTask<ManagedVersionInventoryReadResult> InventoryAsync(string managedRoot,
            IReadOnlyList<ManagedVersionAdmission> admissions, ManagedAppVersion? activeVersion,
            ManagedAppVersion? lastKnownGoodVersion, ManagedAppVersion? failedActivationVersion,
            CancellationToken cancellationToken)
        {
            bool damaged = Interlocked.Increment(ref _reads) >= 2;
            ManagedVersionInventoryReadResult observed = await _inner.InventoryAsync(
                managedRoot, admissions, activeVersion, lastKnownGoodVersion, failedActivationVersion, cancellationToken);
            return ManagedVersionInventoryReadResult.Success(ManagedVersionInventory.Create(
                observed.Inventory!.Versions.Select(row => damaged ? row with
                {
                    Integrity = ManagedVersionIntegrity.Damaged,
                    DamageReason = ManagedVersionDamageReason.ContentMismatch,
                } : row)));
        }

        public ValueTask<ManagedVersionDeleteIssue> DeleteAsync(string managedRoot,
            ManagedVersionAdmission admission, ManagedAppVersion? activeVersion, CancellationToken cancellationToken) =>
            _inner.DeleteAsync(managedRoot, admission, activeVersion, cancellationToken);
    }
}
