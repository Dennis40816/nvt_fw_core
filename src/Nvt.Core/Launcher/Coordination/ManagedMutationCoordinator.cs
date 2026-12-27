// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Persistence;

namespace Nvt.Core.Launcher.Coordination;

/// <summary>Prepared mutation and startup recovery using the exact live application-state writer.</summary>
public sealed partial class ManagedMutationCoordinator : IManagedApplicationInitialization, IDisposable
{
    private readonly string _managedRoot;
    private readonly string _statePath;
    private readonly IVersionManagerStateStore _stateStore;
    private readonly IManagedVersionRepository _repository;
    private readonly ILauncherMutationFence _launcherFence;
    private readonly IManagedPackageSelection _packages;
    private readonly IManagedRetentionPolicy _retention;
    private readonly SemaphoreSlim _mutation = new(1, 1);
    // Guard: Volatile.Read/Write publishes the callback; invocation is under _mutation only.
    private Action? _supersedeRunningCheck;
    private ManagedMutationSnapshot? _current;
    private volatile bool _disposed;

    /// <summary>Creates coordination with explicit paths, repositories and mandatory caller policies.</summary>
    public ManagedMutationCoordinator(string managedRoot, string statePath,
        IVersionManagerStateStore stateStore, IManagedVersionRepository repository,
        ILauncherMutationFence launcherFence, IManagedPackageSelection packages, IManagedRetentionPolicy retention)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(managedRoot);
        _managedRoot = ManagedRootPathIdentity.Normalize(managedRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(statePath);
        _statePath = Path.GetFullPath(statePath);
        _stateStore = stateStore ?? throw new ArgumentNullException(nameof(stateStore));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _launcherFence = launcherFence ?? throw new ArgumentNullException(nameof(launcherFence));
        _packages = packages ?? throw new ArgumentNullException(nameof(packages));
        _retention = retention ?? throw new ArgumentNullException(nameof(retention));
    }

    /// <inheritdoc />
    public async ValueTask<ManagedMutationSnapshot> InitializeAsync(CancellationToken cancellationToken, bool isReadOnly = false)
    {
        return await InitializeWithWriterLeaseTimeoutAsync(
            TimeSpan.Zero,
            cancellationToken,
            isReadOnly).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<ManagedMutationSnapshot> InitializeAfterManagedReadyAsync(
        CancellationToken cancellationToken)
    {
        return await InitializeWithWriterLeaseTimeoutAsync(
            LauncherBootstrapCoordinator.StartupWriterLeaseTimeout,
            cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<ManagedMutationSnapshot> InitializeWithWriterLeaseTimeoutAsync(
        TimeSpan writerLeaseTimeout,
        CancellationToken cancellationToken,
        bool isReadOnly = false)
    {
        await EnterMutationAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await VersionManagementInitialization.LoadAsync(isReadOnly, writerLeaseTimeout,
                ReloadDurableCurrentWithoutLockAsync, AcquireWriteLeaseAsync, PublishStateUnavailable, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            PublishAndReleaseMutation();
        }
    }

    /// <summary>Deletes one exact installed version after the caller supplies rollback-loss consent.</summary>
    public async ValueTask<VersionDeleteOperationResult> DeleteAsync(
        ManagedAppVersion version,
        bool rollbackLossConfirmed,
        CancellationToken cancellationToken)
    {
        await EnterMutationAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using VersionManagerWriteLeaseResult lease = await AcquireSupersedingWriteLeaseAsync(cancellationToken).ConfigureAwait(false);
            if (!lease.IsAcquired)
            {
                ManagedMutationSnapshot unavailable = PublishStateUnavailable();
                return new(
                    new(ManagedVersionDeleteBlock.RecoveryRequired, RequiresRollbackLossWarning: false),
                    VersionDeleteOperationIssue.StateUnavailable,
                    RepositoryIssue: null,
                    unavailable);
            }
            LauncherMutationProtection? launcherProtection = await LoadLauncherProtectionAsync(cancellationToken)
                .ConfigureAwait(false);
            if (launcherProtection is null)
            {
                ManagedMutationSnapshot unavailable = PublishStateUnavailable();
                return new(
                    new(ManagedVersionDeleteBlock.LauncherActivationPending, RequiresRollbackLossWarning: false),
                    VersionDeleteOperationIssue.StateUnavailable,
                    RepositoryIssue: null,
                    unavailable);
            }
            ManagedMutationSnapshot current = await ReloadDurableCurrentWithoutLockAsync(cancellationToken)
                .ConfigureAwait(false);
            if (current.State is not { } state)
            {
                return new(
                    new(ManagedVersionDeleteBlock.RecoveryRequired, RequiresRollbackLossWarning: false),
                    VersionDeleteOperationIssue.StateUnavailable,
                    RepositoryIssue: null,
                    current);
            }
            if (current.InventoryIssue != ManagedVersionInventoryReadIssue.None)
            {
                return new(
                    new(ManagedVersionDeleteBlock.RecoveryRequired, RequiresRollbackLossWarning: false),
                    VersionDeleteOperationIssue.StateUnavailable,
                    RepositoryIssue: null,
                    current);
            }
            if (state.PendingActivation is not null)
            {
                return new(
                    new(ManagedVersionDeleteBlock.RecoveryRequired, RequiresRollbackLossWarning: false),
                    VersionDeleteOperationIssue.StateUnavailable,
                    RepositoryIssue: null,
                    current);
            }
            if (state.PendingMutation is not null)
            {
                current = await RecoverPendingMutationAndRefreshInventoryAsync(
                    current, state, cancellationToken).ConfigureAwait(false);
                state = current.State!;
                if (current.InventoryIssue != ManagedVersionInventoryReadIssue.None || state.PendingMutation is not null)
                {
                    return new(
                        new(ManagedVersionDeleteBlock.RecoveryRequired, RequiresRollbackLossWarning: false),
                        VersionDeleteOperationIssue.StateUnavailable,
                        RepositoryIssue: null,
                        current);
                }
            }
            ManagedVersionInventoryReadResult inventoryResult = await InventoryAsync(
                _managedRoot, _repository, state, cancellationToken).ConfigureAwait(false);
            if (!inventoryResult.IsSuccess)
            {
                ManagedMutationSnapshot unavailable = PublishInventoryUnavailable(state);
                return new(
                    new(ManagedVersionDeleteBlock.RecoveryRequired, RequiresRollbackLossWarning: false),
                    VersionDeleteOperationIssue.StateUnavailable,
                    RepositoryIssue: null,
                    unavailable);
            }
            ManagedVersionInventory inventory = inventoryResult.Inventory!;
            ManagedVersionAdmission? admission = state.Admissions.SingleOrDefault(item => item.Version == version);
            ManagedVersionDeleteDecision decision = VersionManagementPolicy.DecideDelete(
                inventory,
                version,
                launcherProtection,
                admission);
            if (!decision.IsAllowed)
            {
                return new(
                    decision,
                    VersionDeleteOperationIssue.PolicyBlocked,
                    RepositoryIssue: null,
                    current with { Inventory = inventory });
            }
            if (decision.RequiresRollbackLossWarning && !rollbackLossConfirmed)
            {
                return new(
                    decision,
                    VersionDeleteOperationIssue.RollbackConfirmationRequired,
                    RepositoryIssue: null,
                    current with { Inventory = inventory });
            }
            ManagedVersionAdmission exactAdmission = admission ??
                throw new InvalidOperationException("Delete target admission is absent.");
            if (launcherProtection.IsLastKnownGoodOnly(exactAdmission))
            {
                LauncherMutationFenceIssue retired = await _launcherFence.RetireLastKnownGoodOwnerAsync(
                    exactAdmission,
                    cancellationToken).ConfigureAwait(false);
                if (retired != LauncherMutationFenceIssue.None)
                {
                    return new(
                        decision,
                        VersionDeleteOperationIssue.StateUnavailable,
                        RepositoryIssue: null,
                        current with { Inventory = inventory });
                }
            }
            VersionManagerState prepared = state.WithPendingMutation(
                new(ManagedVersionMutationKind.Delete, exactAdmission));
            if (!await TrySaveAsync(_stateStore, prepared, cancellationToken).ConfigureAwait(false))
            {
                return new(
                    decision,
                    VersionDeleteOperationIssue.StateUnavailable,
                    RepositoryIssue: null,
                    current with { Inventory = inventory });
            }
            return await DeletePreparedAsync(current, prepared, decision, exactAdmission, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            PublishAndReleaseMutation();
        }
    }

    private async ValueTask<VersionDeleteOperationResult> DeletePreparedAsync(
        ManagedMutationSnapshot current, VersionManagerState prepared, ManagedVersionDeleteDecision decision,
        ManagedVersionAdmission exactAdmission, CancellationToken cancellationToken)
    {
        _current = current with { State = prepared };
        try
        {
            ManagedVersionDeleteIssue deleteIssue = await _repository.DeleteAsync(
                _managedRoot, exactAdmission, prepared.ActiveVersion, cancellationToken).ConfigureAwait(false);
            if (deleteIssue is not (ManagedVersionDeleteIssue.None or ManagedVersionDeleteIssue.NotInstalled))
            {
                VersionManagerState cleared = prepared.WithPendingMutation(null);
                if (!await TrySaveAsync(_stateStore, cleared, cancellationToken).ConfigureAwait(false))
                {
                    ManagedVersionInventoryReadResult preparedInventory = await InventoryAsync(
                        _managedRoot, _repository, prepared, cancellationToken).ConfigureAwait(false);
                    _current = WithInventory(current, prepared, preparedInventory);
                    return new(
                        decision,
                        VersionDeleteOperationIssue.StateUnavailable,
                        deleteIssue,
                        _current);
                }
                ManagedVersionInventoryReadResult clearedInventory = await InventoryAsync(
                    _managedRoot, _repository, cleared, cancellationToken).ConfigureAwait(false);
                _current = WithInventory(current, cleared, clearedInventory);
                return new(
                    decision,
                    clearedInventory.IsSuccess
                        ? VersionDeleteOperationIssue.RepositoryFailure
                        : VersionDeleteOperationIssue.StateUnavailable,
                    deleteIssue,
                    _current);
            }
            VersionManagerState state = CommitDelete(prepared, exactAdmission);
            ManagedVersionInventoryReadResult inventoryResult = await InventoryAsync(
                _managedRoot, _repository, state, cancellationToken).ConfigureAwait(false);
            if (!inventoryResult.IsSuccess)
            {
                _current = WithInventory(current, prepared, inventoryResult);
                return new(
                    decision,
                    VersionDeleteOperationIssue.StateUnavailable,
                    deleteIssue,
                    _current);
            }
            ManagedVersionInventory inventory = inventoryResult.Inventory!;
            state = ClearRetentionReviewIfAtOrBelowThreshold(_retention, state, inventory);
            if (!await TrySaveAsync(_stateStore, state, cancellationToken).ConfigureAwait(false))
            {
                ManagedVersionInventoryReadResult durableInventory = await InventoryAsync(
                    _managedRoot, _repository, prepared, cancellationToken).ConfigureAwait(false);
                _current = WithInventory(current, prepared, durableInventory);
                return new(
                    decision,
                    VersionDeleteOperationIssue.StateUnavailable,
                    deleteIssue,
                    _current);
            }
            _current = current with
            {
                State = state,
                Inventory = inventory,
                InventoryIssue = ManagedVersionInventoryReadIssue.None,
            };
            return new(decision, VersionDeleteOperationIssue.None, deleteIssue, _current);
        }
        catch (OperationCanceledException)
        {
            await RecoverCancelledMutationAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        // No wait handle is used. Owners and queued callers still need to release the semaphore.
        _disposed = true;
    }
}
