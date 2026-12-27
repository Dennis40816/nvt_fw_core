// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Persistence;

namespace Nvt.Core.Launcher.Coordination;

public sealed partial class ManagedMutationCoordinator
{
    private async ValueTask RecoverCancelledMutationAsync()
    {
        try
        {
            _ = await ReloadDurableCurrentWithoutLockAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Preserve the original cancellation. A later writable reload can retry recovery.
        }
    }

    private async ValueTask<ManagedMutationSnapshot> RecoverPendingMutationAndRefreshInventoryAsync(
        ManagedMutationSnapshot current,
        VersionManagerState state,
        CancellationToken cancellationToken)
    {
        state = await ReconcilePendingMutationAsync(
            state, _managedRoot, _stateStore, _repository, _retention, cancellationToken).ConfigureAwait(false);
        ManagedVersionInventoryReadResult inventory = await InventoryAsync(
            _managedRoot, _repository, state, cancellationToken).ConfigureAwait(false);
        _current = WithInventory(current, state, inventory);
        return _current;
    }

    // The caller holds the exact writer and has already checked the launcher journal.
    internal static async ValueTask<VersionManagerState> ReconcilePendingMutationAsync(
        VersionManagerState state, string managedRoot, IVersionManagerStateStore stateStore,
        IManagedVersionRepository repository, IManagedRetentionPolicy? retention,
        CancellationToken cancellationToken)
    {
        PendingManagedVersionMutation pending = state.PendingMutation ??
            throw new InvalidOperationException("No managed-version mutation requires recovery.");
        ManagedVersionInventoryReadResult inventoryResult = await InventoryAsync(
            managedRoot, repository, state, cancellationToken).ConfigureAwait(false);
        if (!inventoryResult.IsSuccess)
        {
            return state;
        }
        ManagedVersionInventory inventory = inventoryResult.Inventory!;
        VersionManagerState? converged = null;
        if (pending.Kind == ManagedVersionMutationKind.Install)
        {
            InstalledVersionSnapshot? row = inventory.Find(pending.Admission.Version);
            if (row is null)
            {
                converged = state.WithPendingMutation(null);
            }
            else if (row.AdmissionState == ManagedVersionAdmissionState.RecoveryCandidate &&
                     row.Integrity == ManagedVersionIntegrity.Healthy &&
                     row.ObservedAdmission == pending.Admission)
            {
                converged = CommitInstall(state, pending.Admission);
                if (retention is not null)
                {
                    ManagedVersionInventoryReadResult committedInventoryResult = await InventoryAsync(
                        managedRoot, repository, converged, cancellationToken).ConfigureAwait(false);
                    if (!committedInventoryResult.IsSuccess)
                    {
                        return state;
                    }
                    converged = MarkRetentionReviewDue(retention, converged, committedInventoryResult.Inventory!,
                        updateSucceeded: true);
                }
            }
        }
        else
        {
            ManagedVersionDeleteIssue issue = await repository.DeleteAsync(
                managedRoot, pending.Admission, state.ActiveVersion, cancellationToken).ConfigureAwait(false);
            if (issue is ManagedVersionDeleteIssue.None or ManagedVersionDeleteIssue.NotInstalled)
            {
                converged = CommitDelete(state, pending.Admission);
                if (retention is not null && converged.RetentionReviewDue)
                {
                    ManagedVersionInventoryReadResult committedInventoryResult = await InventoryAsync(
                        managedRoot, repository, converged, cancellationToken).ConfigureAwait(false);
                    if (!committedInventoryResult.IsSuccess)
                    {
                        return state;
                    }
                    converged = ClearRetentionReviewIfAtOrBelowThreshold(
                        retention, converged, committedInventoryResult.Inventory!);
                }
            }
        }

        return converged is not null &&
               await TrySaveAsync(stateStore, converged, cancellationToken).ConfigureAwait(false)
            ? converged
            : state;
    }

    private static VersionManagerState CommitInstall(
        VersionManagerState state,
        ManagedVersionAdmission admission)
    {
        _ = state.PendingMutation is
        { Kind: ManagedVersionMutationKind.Install, Admission: var pendingAdmission } &&
            pendingAdmission == admission
                ? true
                : throw new InvalidOperationException("Install commit differs from its durable journal.");
        return state.CompletePendingMutation(
            [.. state.Admissions, admission],
            state.LastKnownGoodVersion,
            state.FailedActivationVersion);
    }

    private static VersionManagerState MarkRetentionReviewDue(
        IManagedRetentionPolicy retention, VersionManagerState state,
        ManagedVersionInventory inventory,
        bool updateSucceeded)
    {
        return !state.RetentionReviewDue &&
               retention.ShouldOfferRetentionReview(inventory, updateSucceeded)
            ? state.WithRetentionReviewDue(retentionReviewDue: true)
            : state;
    }

    private static VersionManagerState ClearRetentionReviewIfAtOrBelowThreshold(
        IManagedRetentionPolicy retention, VersionManagerState state,
        ManagedVersionInventory inventory)
    {
        return state.RetentionReviewDue &&
               retention.ShouldClearRetentionReview(inventory)
            ? state.WithRetentionReviewDue(retentionReviewDue: false)
            : state;
    }

    private static VersionManagerState CommitDelete(
        VersionManagerState state,
        ManagedVersionAdmission admission)
    {
        _ = state.PendingMutation is
        { Kind: ManagedVersionMutationKind.Delete, Admission: var pendingAdmission } &&
            pendingAdmission == admission
                ? true
                : throw new InvalidOperationException("Delete commit differs from its durable journal.");
        return state.CompletePendingMutation(
            state.Admissions.Where(item => item.Version != admission.Version),
            state.LastKnownGoodVersion == admission.Version ? null : state.LastKnownGoodVersion,
            state.FailedActivationVersion == admission.Version ? null : state.FailedActivationVersion);
    }

    private static async ValueTask<bool> TrySaveAsync(
        IVersionManagerStateStore stateStore, VersionManagerState state,
        CancellationToken cancellationToken)
    {
        VersionManagerStateSaveResult saved = await stateStore.TrySaveAsync(
            state,
            cancellationToken).ConfigureAwait(false);
        return saved.IsSuccess;
    }

    private async ValueTask SaveOrThrowAsync(
        VersionManagerState state,
        CancellationToken cancellationToken)
    {
        if (!await TrySaveAsync(_stateStore, state, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("Version-manager state is unavailable.");
        }
    }

    private VersionManagerState EmptyState()
    {
        return VersionManagerState.Create(null, null, null, [], null, null, false, managedRootIdentity: _managedRoot);
    }

    private static InvalidOperationException InvalidState()
    {
        return new("Version-manager state is invalid and requires recovery.");
    }

    private async ValueTask EnterMutationAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _mutation.WaitAsync(cancellationToken).ConfigureAwait(false);
        if (_disposed)
        {
            _ = _mutation.Release();
            throw new ObjectDisposedException(nameof(ManagedMutationCoordinator));
        }
    }
}
