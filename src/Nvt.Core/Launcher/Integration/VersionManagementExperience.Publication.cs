// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;

namespace Nvt.Core.Launcher.Integration;

public sealed partial class VersionManagementExperience
{
    private ReloadObservation CaptureReloadObservation()
    {
        lock (_generationSync)
        {
            bool recovering = _current is null || !HasUsableAuthority(_current);
            return new ReloadObservation(recovering ? _recoverableSourceAuthority : _current, recovering, _activeCheck);
        }
    }

    private void ObserveCoordinatorSnapshot(ManagedMutationSnapshot snapshot, object? context, bool isRelease)
    {
        lock (_generationSync)
        {
            if (_disposed) { return; }
            MutationObservation? observation = _services.MutationObservation.Value;
            // Only a new coordinator snapshot can change this operation's receipt at release.
            if (isRelease && (observation?.Observed is not { } observed || ReferenceEquals(observed, snapshot))) { return; }
            VersionManagementSnapshot receipt;
            if (context is ReloadObservation reload)
            {
                receipt = PublishReloadedSnapshot(snapshot, reload);
            }
            else if (snapshot.StateIssue == VersionManagerStateLoadIssue.Unavailable)
            {
                receipt = PublishStateUnavailable();
            }
            else if (_current is not { } current)
            {
                return;
            }
            else if (snapshot.InventoryIssue != ManagedVersionInventoryReadIssue.None)
            {
                receipt = PublishUnavailableUnderLock(snapshot.State, snapshot.StateIssue);
            }
            else
            {
                _current = current with
                {
                    State = snapshot.State,
                    Inventory = snapshot.Inventory,
                    StateIssue = snapshot.StateIssue,
                    InventoryIssue = snapshot.InventoryIssue,
                };
                receipt = RequirePublishedSnapshotUnderLock();
            }
            observation?.Record(snapshot, receipt);
        }
    }

    private MutationObservation ObserveMutation()
    {
        return new(this);
    }

    private sealed class MutationObservation : IDisposable
    {
        private readonly VersionManagementExperience _owner;
        private readonly MutationObservation? _prior;
        // Guard: the coordinator's _mutation writes the receipt before completing this invocation.
        private (ManagedMutationSnapshot Observed, VersionManagementSnapshot Snapshot)? _receipt;

        internal MutationObservation(VersionManagementExperience owner)
        {
            _owner = owner;
            _prior = owner._services.MutationObservation.Value;
            owner._services.MutationObservation.Value = this;
        }

        internal VersionManagementSnapshot Snapshot
        {
            get
            {
                // Disposal discards the final publication. Never return the pre-mutation snapshot as its receipt.
                _owner.ThrowIfDisposed();
                return _receipt?.Snapshot ?? throw new InvalidOperationException("Version-manager state is invalid and requires recovery.");
            }
        }

        internal ManagedMutationSnapshot? Observed => _receipt?.Observed;

        internal void Record(ManagedMutationSnapshot observed, VersionManagementSnapshot snapshot)
        {
            _receipt = (observed, snapshot);
        }

        public void Dispose()
        {
            _owner._services.MutationObservation.Value = _prior;
        }
    }

    private sealed record ReloadObservation(VersionManagementSnapshot? Prior, bool Recovering, DiscoveryCheck? Check);

    private VersionManagementSnapshot PublishReloadedSnapshot(ManagedMutationSnapshot snapshot, ReloadObservation observation)
    {
        VersionManagerState? state = snapshot.State;
        bool usable = state is not null && snapshot.InventoryIssue == ManagedVersionInventoryReadIssue.None;
        bool sameSource = usable && observation.Prior?.State?.UpdateSource == state?.UpdateSource;
        bool sameContext = sameSource && observation.Prior?.State?.ActiveVersion == state?.ActiveVersion;
        if (!sameContext) { CancelRunningCheckUnderLock(); }
        if (usable || snapshot.StateIssue is VersionManagerStateLoadIssue.ManagedRootMismatch or VersionManagerStateLoadIssue.Invalid)
        {
            _recoverableSourceAuthority = null;
        }

        // The caller observed the check at capture. Installation needs its result if it finished during I/O.
        DiscoveryCheck? check = sameContext ? observation.Check : null;
        VersionManagementSnapshot captured = Project(observation.Prior);
        _current = check is not null && _current?.Generation == check.Generation ? Project(_current) : captured;
        return check is { Token.IsCancellationRequested: false } ? WithCheckInProgress(captured, check) : captured;

        VersionManagementSnapshot Project(VersionManagementSnapshot? prior)
        {
            VersionManagementSnapshot? retained = sameContext && !observation.Recovering ? prior : null;
            VersionManagementSnapshot? registry = sameSource ? prior : null;
            // A registry revision accepted by another process supersedes the catalog admitted under the prior one.
            bool superseded = sameSource && prior?.State?.SourceRegistryState != state?.SourceRegistryState;
            return new(state, snapshot.Inventory, sameContext && !superseded ? prior?.Catalog : null,
                superseded ? null : retained?.VerifiedCandidate,
                retained?.SourceStatus ?? (state is { UpdateSource: null }
                    ? VersionSourceStatus.NotConfigured : VersionSourceStatus.Offline),
                retained?.CatalogIssue, retained?.Generation ?? 0, !superseded && retained?.ShouldPromptForUpdate == true,
                snapshot.StateIssue, snapshot.InventoryIssue,
                state?.SourceRegistryState?.IsManualPin == true ? VersionRegistryStatus.ManualPin
                    : registry?.RegistryStatus ?? VersionRegistryStatus.NotConfigured,
                registry?.RegistryIssue ?? UpdateSourceRegistryIssue.None);
        }
    }

    private async ValueTask<VersionManagementSnapshot> RequireCurrentAsync(
        ManagedMutationCoordinator.SourceTransaction transaction, CancellationToken cancellationToken)
    {
        lock (_generationSync)
        {
            if (_current is { } current && HasUsableAuthority(current)) { return current; }
        }
        if (await transaction.AcquireWriterAsync(cancellationToken).ConfigureAwait(false))
        {
            _ = await transaction.ReloadAsync(cancellationToken).ConfigureAwait(false);
        }
        else
        {
            _ = transaction.PublishStateUnavailable();
        }
        return PublishedSnapshot();
    }

    private VersionManagementSnapshot PublishStateUnavailable()
    {
        lock (_generationSync)
        {
            return PublishUnavailableUnderLock(_current?.State, VersionManagerStateLoadIssue.Unavailable);
        }
    }

    private VersionManagementSnapshot PublishUnavailableUnderLock(VersionManagerState? state, VersionManagerStateLoadIssue stateIssue)
    {
        CancelRunningCheckUnderLock();
        if (_current is { } current && HasUsableAuthority(current)) { _recoverableSourceAuthority = current; }
        _current = new(state, ManagedVersionInventory.Create([]), null, null, VersionSourceStatus.Offline,
            null, 0, false, stateIssue, ManagedVersionInventoryReadIssue.Unavailable,
            _current?.RegistryStatus ?? VersionRegistryStatus.NotConfigured, _current?.RegistryIssue ?? UpdateSourceRegistryIssue.None);
        return _current;
    }

    private static bool HasUsableAuthority(VersionManagementSnapshot snapshot) =>
        snapshot.StateIssue == VersionManagerStateLoadIssue.None &&
        snapshot.InventoryIssue == ManagedVersionInventoryReadIssue.None;

    private VersionManagementSnapshot PublishedSnapshot()
    {
        lock (_generationSync) { return RequirePublishedSnapshotUnderLock(); }
    }

    private VersionManagementSnapshot RequirePublishedSnapshotUnderLock()
    {
        if (_current is null) { throw new InvalidOperationException("Version-manager state is invalid and requires recovery."); }
        return _activeCheck is { } check ? WithCheckInProgress(_current, check) : _current;
    }

    private DiscoveryCheck BeginCheckUnderLock(VersionManagementSnapshot current, bool registry, CancellationToken token)
    {
        long generation = _session.BeginCheck();
        CancelRunningCheckUnderLock();
        DiscoveryCheck owned;
        CancellationTokenSource? cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
        try
        {
            owned = new(cancellation, generation, current, registry, cancellation.Token);
            _activeCheck = owned;
            cancellation = null;
        }
        finally { cancellation?.Dispose(); }
        return owned;
    }

    // Checking belongs to the observer's receipt. A later cancellation must never restore an older inventory.
    private static VersionManagementSnapshot WithCheckInProgress(VersionManagementSnapshot current, DiscoveryCheck check)
    {
        return current with
        {
            SourceStatus = VersionSourceStatus.Checking,
            CatalogIssue = check.IsRegistryCheck ? null : current.CatalogIssue,
            Generation = check.Generation,
            ShouldPromptForUpdate = false,
        };
    }

    private void SupersedeRunningCheck()
    {
        lock (_generationSync)
        {
            _ = _session.BeginCheck();
            if (_activeCheck is not null && _current is { ShouldPromptForUpdate: true } current)
            {
                _current = current with { ShouldPromptForUpdate = false };
            }
            CancelRunningCheckUnderLock();
        }
    }

    private void CancelRunningCheckUnderLock()
    {
        _activeCheck?.Cancellation.Cancel();
        _activeCheck?.Cancellation.Dispose();
        _activeCheck = null;
    }

    private bool OwnsCheck(DiscoveryCheck check)
    {
        lock (_generationSync) { return ReferenceEquals(_activeCheck?.Cancellation, check.Cancellation); }
    }

    private void CompleteOwnedCheckUnderLock(DiscoveryCheck check)
    {
        if (ReferenceEquals(_activeCheck?.Cancellation, check.Cancellation))
        {
            _activeCheck = null;
            check.Cancellation.Dispose();
        }
    }

    private void RestoreCancelledCheck(DiscoveryCheck check)
    {
        lock (_generationSync)
        {
            CompleteOwnedCheckUnderLock(check);
        }
    }

    internal UpdateCatalogVersionSnapshot? SelectPackage(VersionManagerState state, ManagedAppVersion version)
    {
        lock (_generationSync)
        {
            if (_current is not { } current || !HasUsableAuthority(current) ||
                current.State is not { } observedState || observedState.UpdateSource != state.UpdateSource ||
                observedState.ActiveVersion != state.ActiveVersion)
            {
                return null;
            }
            UpdateCatalogVersionSnapshot? package = current.Catalog?.Versions.SingleOrDefault(row => row.Version == version);
            if (package is not null) { UpdateCatalogSnapshot.ValidatePackage(_services.Limits, package); }
            return package;
        }
    }
}
