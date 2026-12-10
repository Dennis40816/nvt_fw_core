// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Xunit;
using static Nvt.Core.Tests.Launcher.Coordination.ManagedMutationTestSupport;

namespace Nvt.Core.Tests.Launcher.Coordination;

/// <summary>Entry-point recovery retries preserve inventory and publication boundaries.</summary>
public sealed class ManagedMutationRecoveryStepTests
{
    /// <summary>Install retries the journal left by its first reload without another durable load.</summary>
    [Theory]
    [InlineData(ManagedVersionMutationKind.Install)]
    [InlineData(ManagedVersionMutationKind.Delete)]
    public async Task InstallRetryConvergesAfterReloadSaveFailure(ManagedVersionMutationKind kind)
    {
        using var fixture = new RecoveryFixture(kind);

        VersionInstallOperationResult result = await fixture.InstallAsync();

        Assert.Equal(ManagedVersionInstallIssue.PackageUnavailable, result.Install.Issue);
        fixture.AssertRecovered(result.Snapshot);
        Assert.Equal([
            "load", "save:1:0", "publish:False:2:1:True:None", "save:3:1",
            "publish:True:4:2:False:None",
        ], fixture.Trace);
    }

    /// <summary>Delete retries before taking its separate policy inventory and publishing that observation.</summary>
    [Theory]
    [InlineData(ManagedVersionMutationKind.Install)]
    [InlineData(ManagedVersionMutationKind.Delete)]
    public async Task DeleteRetryConvergesAfterReloadSaveFailure(ManagedVersionMutationKind kind)
    {
        using var fixture = new RecoveryFixture(kind);

        VersionDeleteOperationResult result = await fixture.DeleteAsync();

        Assert.Equal(VersionDeleteOperationIssue.PolicyBlocked, result.OperationIssue);
        Assert.Equal(ManagedVersionDeleteBlock.ActiveVersion, result.Decision.Block);
        Assert.False(result.Decision.RequiresRollbackLossWarning);
        Assert.Null(result.RepositoryIssue);
        fixture.AssertRecovered(result.Snapshot);
        Assert.Equal([
            "load", "save:1:0", "publish:False:2:1:True:None", "save:3:1",
            "publish:False:5:2:False:None", "publish:True:5:2:False:None",
        ], fixture.Trace);
    }

    /// <summary>Install publishes the recovered state with unavailable inventory when the refresh fails.</summary>
    [Theory]
    [InlineData(ManagedVersionMutationKind.Install)]
    [InlineData(ManagedVersionMutationKind.Delete)]
    public async Task InstallRetrySecondInventoryFailurePublishesUnavailable(ManagedVersionMutationKind kind)
    {
        using var fixture = new RecoveryFixture(kind, RetryOutcome.InventoryUnavailable);

        VersionInstallOperationResult result = await fixture.InstallAsync();

        Assert.Equal(ManagedVersionInstallIssue.StateUnavailable, result.Install.Issue);
        Assert.False(result.Install.WasAlreadyInstalled);
        Assert.Null(result.Install.Admission);
        fixture.AssertUnavailable(result.Snapshot);
    }

    /// <summary>Delete retains its recovery block and typed issue when the retry refresh fails.</summary>
    [Theory]
    [InlineData(ManagedVersionMutationKind.Install)]
    [InlineData(ManagedVersionMutationKind.Delete)]
    public async Task DeleteRetrySecondInventoryFailurePublishesUnavailable(ManagedVersionMutationKind kind)
    {
        using var fixture = new RecoveryFixture(kind, RetryOutcome.InventoryUnavailable);

        VersionDeleteOperationResult result = await fixture.DeleteAsync();

        AssertDeleteUnavailable(result);
        fixture.AssertUnavailable(result.Snapshot);
    }

    /// <summary>Install cancellation during retry leaves the first reload as the final published snapshot.</summary>
    [Theory]
    [InlineData(ManagedVersionMutationKind.Install)]
    [InlineData(ManagedVersionMutationKind.Delete)]
    public async Task InstallRetryCancellationPreservesReloadPublication(ManagedVersionMutationKind kind)
    {
        using var fixture = new RecoveryFixture(kind, RetryOutcome.Cancellation);

        OperationCanceledException failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => fixture.InstallAsync().AsTask());

        Assert.Equal(fixture.Cancellation.Token, failure.CancellationToken);
        fixture.AssertInterrupted();
    }

    /// <summary>Delete cancellation propagates without publishing a partially recovered state.</summary>
    [Theory]
    [InlineData(ManagedVersionMutationKind.Install)]
    [InlineData(ManagedVersionMutationKind.Delete)]
    public async Task DeleteRetryCancellationPreservesReloadPublication(ManagedVersionMutationKind kind)
    {
        using var fixture = new RecoveryFixture(kind, RetryOutcome.Cancellation);

        OperationCanceledException failure = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => fixture.DeleteAsync().AsTask());

        Assert.Equal(fixture.Cancellation.Token, failure.CancellationToken);
        fixture.AssertInterrupted();
    }

    /// <summary>An unexpected install retry exception propagates unchanged after final publication.</summary>
    [Theory]
    [InlineData(ManagedVersionMutationKind.Install)]
    [InlineData(ManagedVersionMutationKind.Delete)]
    public async Task InstallRetryExceptionPreservesReloadPublication(ManagedVersionMutationKind kind)
    {
        using var fixture = new RecoveryFixture(kind, RetryOutcome.Fault);

        NotSupportedException failure = await Assert.ThrowsAsync<NotSupportedException>(
            () => fixture.InstallAsync().AsTask());

        Assert.Same(fixture.Failure, failure);
        fixture.AssertInterrupted();
    }

    /// <summary>An unexpected delete retry exception propagates unchanged after final publication.</summary>
    [Theory]
    [InlineData(ManagedVersionMutationKind.Install)]
    [InlineData(ManagedVersionMutationKind.Delete)]
    public async Task DeleteRetryExceptionPreservesReloadPublication(ManagedVersionMutationKind kind)
    {
        using var fixture = new RecoveryFixture(kind, RetryOutcome.Fault);

        NotSupportedException failure = await Assert.ThrowsAsync<NotSupportedException>(
            () => fixture.DeleteAsync().AsTask());

        Assert.Same(fixture.Failure, failure);
        fixture.AssertInterrupted();
    }

    /// <summary>Install still refuses work when the retry cannot commit recovery.</summary>
    [Theory]
    [InlineData(ManagedVersionMutationKind.Install)]
    [InlineData(ManagedVersionMutationKind.Delete)]
    public async Task InstallRetrySaveFailurePublishesPendingMutation(ManagedVersionMutationKind kind)
    {
        using var fixture = new RecoveryFixture(kind, RetryOutcome.SaveFailure);

        VersionInstallOperationResult result = await fixture.InstallAsync();

        Assert.Equal(ManagedVersionInstallIssue.StateUnavailable, result.Install.Issue);
        fixture.AssertStillPending(result.Snapshot);
    }

    /// <summary>Delete retains its recovery block when both recovery saves fail.</summary>
    [Theory]
    [InlineData(ManagedVersionMutationKind.Install)]
    [InlineData(ManagedVersionMutationKind.Delete)]
    public async Task DeleteRetrySaveFailurePublishesPendingMutation(ManagedVersionMutationKind kind)
    {
        using var fixture = new RecoveryFixture(kind, RetryOutcome.SaveFailure);

        VersionDeleteOperationResult result = await fixture.DeleteAsync();

        AssertDeleteUnavailable(result);
        fixture.AssertStillPending(result.Snapshot);
    }

    /// <summary>The inventory refresh after the retry still observes the caller's cancellation.</summary>
    [Theory]
    [InlineData(ManagedVersionMutationKind.Install)]
    [InlineData(ManagedVersionMutationKind.Delete)]
    public async Task InstallRetryInventoryRefreshObservesCancellation(ManagedVersionMutationKind kind)
    {
        using var fixture = new RecoveryFixture(kind);
        bool refreshSawCancellation = false;
        fixture.Repository.BeforeInventory = token =>
        {
            // The first inventory read after the recovery save is the refresh in the shared recovery step.
            if (fixture.Store.SaveCount != 2) { return; }
            fixture.Cancellation.Cancel();
            refreshSawCancellation = token.IsCancellationRequested;
            token.ThrowIfCancellationRequested();
        };

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fixture.InstallAsync().AsTask());

        Assert.True(refreshSawCancellation);
        Assert.Equal(2, fixture.Store.SaveCount);
        Assert.Null(fixture.Store.State.PendingMutation);
        Assert.False(fixture.Store.HoldsWriter);
    }

    /// <summary>Install after the retry starts from the recovered state, not from the journal it replaced.</summary>
    [Fact]
    public async Task InstallAfterRetryStartsFromRecoveredState()
    {
        using var fixture = new RecoveryFixture(ManagedVersionMutationKind.Delete);

        VersionInstallOperationResult result = await fixture.InstallAsync("0.10.6");

        Assert.Equal(ManagedVersionInstallIssue.None, result.Install.Issue);
        Assert.Null(fixture.Store.State.PendingMutation);
        Assert.Contains(fixture.Store.State.Admissions, item => item.Version == ManagedAppVersion.Parse("0.10.6"));
        Assert.DoesNotContain(fixture.Store.State.Admissions, item => item.Version == ManagedAppVersion.Parse("0.10.4"));
    }

    /// <summary>A failed install stays StateUnavailable when its journal clears but the refresh cannot read inventory.</summary>
    [Fact]
    public async Task FailedInstallRefreshFailureMapsToStateUnavailable()
    {
        VersionManagerState initial = State([Admission("0.10.5")], "0.10.5", "0.10.5");
        using var store = new MemoryStateStore(initial);
        var repository = new TransactionRepository(initial.Admissions)
        {
            InstallIssue = ManagedVersionInstallIssue.PromotionFailed,
        };
        store.BeforeSave = saved =>
        {
            if (repository.InstallCalls == 1 && saved.PendingMutation is null)
            {
                repository.InventoryResultOverride = ManagedVersionInventoryReadResult.Unavailable();
            }
        };
        using ManagedMutationCoordinator coordinator = ManagedMutationTestFactory.Create("managed-root", store,
            new FixedPackageSelection(Catalog("0.10.6")), repository);

        VersionInstallOperationResult result = await coordinator.InstallAsync(
            ManagedAppVersion.Parse("0.10.6"), TestContext.Current.CancellationToken);

        Assert.Equal(ManagedVersionInstallIssue.StateUnavailable, result.Install.Issue);
        Assert.Null(store.State.PendingMutation);
        Assert.Equal(ManagedVersionInventoryReadIssue.Unavailable, result.Snapshot.InventoryIssue);
    }

    private static void AssertDeleteUnavailable(VersionDeleteOperationResult result)
    {
        Assert.Equal(VersionDeleteOperationIssue.StateUnavailable, result.OperationIssue);
        Assert.Equal(ManagedVersionDeleteBlock.RecoveryRequired, result.Decision.Block);
        Assert.False(result.Decision.RequiresRollbackLossWarning);
        Assert.Null(result.RepositoryIssue);
    }

    private enum RetryOutcome { Success, InventoryUnavailable, Cancellation, Fault, SaveFailure }

    private sealed class RecoveryFixture : IDisposable
    {
        private readonly ManagedMutationCoordinator _coordinator;
        private readonly ManagedVersionMutationKind _kind;
        private readonly VersionManagerState _prepared;
        private readonly List<ManagedMutationSnapshot> _snapshots = [];

        internal RecoveryFixture(ManagedVersionMutationKind kind, RetryOutcome outcome = RetryOutcome.Success)
        {
            _kind = kind;
            VersionManagerState state = State([Admission("0.10.5"), Admission("0.10.4")], "0.10.5", "0.10.5");
            _prepared = state.WithPendingMutation(new(kind,
                Admission(kind == ManagedVersionMutationKind.Install ? "0.10.6" : "0.10.4")));
            Store = new(_prepared, failOnSave: 1);
            Repository = new(state.Admissions);
            _coordinator = ManagedMutationTestFactory.Create("managed-root", Store,
                new FixedPackageSelection(Catalog("0.10.6")), Repository);
            Store.BeforeLoad = () => Trace.Add("load");
            Store.BeforeSave = _ =>
            {
                Assert.True(Store.HoldsWriter);
                Trace.Add($"save:{Repository.InventoryCalls}:{Store.SaveCount}");
                if (Store.SaveCount != 1) { return; }
                switch (outcome)
                {
                    case RetryOutcome.InventoryUnavailable:
                        Repository.InventoryResultOverride = ManagedVersionInventoryReadResult.Unavailable();
                        break;
                    case RetryOutcome.Cancellation:
                        Cancellation.Cancel();
                        throw new OperationCanceledException(Cancellation.Token);
                    case RetryOutcome.Fault:
                        throw Failure;
                    case RetryOutcome.SaveFailure:
                        Store.FailOnSave = 2;
                        break;
                }
            };
            _coordinator.ObserveExperienceSnapshot = (snapshot, _, final) =>
            {
                Assert.Equal(!final, Store.HoldsWriter);
                Trace.Add($"publish:{final}:{Repository.InventoryCalls}:{Store.SaveCount}:" +
                    $"{snapshot.State!.PendingMutation is not null}:{snapshot.InventoryIssue}");
                _snapshots.Add(snapshot);
            };
        }

        internal FailingStateStore Store { get; }
        internal TransactionRepository Repository { get; }
        internal CancellationTokenSource Cancellation { get; } =
            CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        internal NotSupportedException Failure { get; } = new("Injected recovery failure.");
        internal List<string> Trace { get; } = [];

        internal ValueTask<VersionInstallOperationResult> InstallAsync(string version = "0.10.7") =>
            _coordinator.InstallAsync(ManagedAppVersion.Parse(version), Cancellation.Token);

        internal ValueTask<VersionDeleteOperationResult> DeleteAsync() =>
            _coordinator.DeleteAsync(ManagedAppVersion.Parse("0.10.5"), false, Cancellation.Token);

        internal void AssertRecovered(ManagedMutationSnapshot snapshot)
        {
            Assert.Same(snapshot, _snapshots[^1]);
            Assert.NotNull(_snapshots[0].State!.PendingMutation);
            Assert.NotSame(_snapshots[0], snapshot);
            Assert.Null(snapshot.State!.PendingMutation);
            Assert.Equal(VersionManagerStateLoadIssue.None, snapshot.StateIssue);
            Assert.Equal(ManagedVersionInventoryReadIssue.None, snapshot.InventoryIssue);
            Assert.Equal(CoordinationStateCodec.Encode(Store.State), CoordinationStateCodec.Encode(snapshot.State));
            Assert.Equal(_kind == ManagedVersionMutationKind.Install ? 2 : 1, snapshot.Inventory.HealthyCount);
            Assert.Equal(2, Store.SaveCount);
            AssertRepositoryCalls();
        }

        internal void AssertUnavailable(ManagedMutationSnapshot snapshot)
        {
            Assert.Same(snapshot, _snapshots[^1]);
            Assert.NotNull(_snapshots[0].State!.PendingMutation);
            Assert.Null(snapshot.State!.PendingMutation);
            Assert.Null(Store.State.PendingMutation);
            Assert.Equal(VersionManagerStateLoadIssue.None, snapshot.StateIssue);
            Assert.Equal(ManagedVersionInventoryReadIssue.Unavailable, snapshot.InventoryIssue);
            Assert.Empty(snapshot.Inventory.Versions);
            Assert.Equal([
                "load", "save:1:0", "publish:False:2:1:True:None", "save:3:1",
                "publish:True:4:2:False:Unavailable",
            ], Trace);
            AssertRepositoryCalls();
        }

        internal void AssertStillPending(ManagedMutationSnapshot snapshot)
        {
            Assert.Same(snapshot, _snapshots[^1]);
            Assert.Equal(CoordinationStateCodec.Encode(_prepared), CoordinationStateCodec.Encode(snapshot.State!));
            Assert.Equal(CoordinationStateCodec.Encode(_prepared), CoordinationStateCodec.Encode(Store.State));
            Assert.Equal(ManagedVersionInventoryReadIssue.None, snapshot.InventoryIssue);
            Assert.Equal([
                "load", "save:1:0", "publish:False:2:1:True:None", "save:3:1",
                "publish:True:4:2:True:None",
            ], Trace);
            AssertRepositoryCalls();
        }

        internal void AssertInterrupted()
        {
            Assert.Same(_snapshots[0], _snapshots[1]);
            Assert.Equal(CoordinationStateCodec.Encode(_prepared), CoordinationStateCodec.Encode(Store.State));
            Assert.Equal(1, Store.SaveCount);
            Assert.Equal([
                "load", "save:1:0", "publish:False:2:1:True:None", "save:3:1",
                "publish:True:3:1:True:None",
            ], Trace);
            AssertRepositoryCalls();
        }

        private void AssertRepositoryCalls()
        {
            Assert.Equal(0, Repository.InstallCalls);
            Assert.Equal(_kind == ManagedVersionMutationKind.Delete ? 2 : 0, Repository.DeleteCalls);
            Assert.Equal(1, Store.WriteLeaseCount);
            Assert.False(Store.HoldsWriter);
        }

        public void Dispose()
        {
            _coordinator.Dispose();
            Store.Dispose();
            Cancellation.Dispose();
        }
    }
}
