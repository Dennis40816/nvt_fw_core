// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Persistence;

namespace Nvt.Core.Launcher.Coordination;

public sealed partial class LauncherBootstrapCoordinator
{
    private async ValueTask<ActiveAttemptRecovery> RecoverBeforeLaunchAsync(
        VersionManagerState appState,
        LauncherBootstrapState launcherState,
        VersionManagerWriteLeaseResult writer,
        CancellationToken cancellationToken)
    {
        PendingLauncherActivation? pending = launcherState.Pending;
        VersionActivationPhase? appPhase = appState.PendingActivation?.Phase;
        if (appState.PendingMutation is not null)
        {
            if (pending is not null || VersionRepository is null || !writer.HoldsStatePath(_statePath))
            {
                return new(LauncherBootstrapOutcome.AppMutationPending, appState, launcherState, Failed: null);
            }
        }
        else if (appPhase == VersionActivationPhase.ActiveLaunchRecorded
            ? pending?.Phase == LauncherActivationPhase.Requested
            : HasCrossJournalConflict(appState, launcherState))
        {
            return new(LauncherBootstrapOutcome.AppMutationPending, appState, launcherState, Failed: null);
        }

        // Either READY commit can clear its journal while the other process is still running.
        if (await _process.GetLifetimeStatusAsync(_statePath, ManagedProcessLifetimeKind.Launcher, cancellationToken)
                .ConfigureAwait(false) != ManagedProcessLifetimeStatus.Exited ||
            await _process.GetLifetimeStatusAsync(_statePath, ManagedProcessLifetimeKind.Application, cancellationToken)
                .ConfigureAwait(false) != ManagedProcessLifetimeStatus.Exited)
        {
            return appState.PendingMutation is not null ||
                (pending is not null && appPhase is VersionActivationPhase.ActiveLaunchRecorded or VersionActivationPhase.Requested)
                ? new(LauncherBootstrapOutcome.AppMutationPending, appState, launcherState, Failed: null)
                : new(LauncherBootstrapOutcome.TerminationUnconfirmed, appState, launcherState,
                    pending?.Candidate ?? launcherState.Active);
        }

        if (appState.PendingMutation is not null)
        {
            appState = await ManagedMutationCoordinator.ReconcilePendingMutationAsync(
                appState, _managedRoot, _appStateStore, VersionRepository!, retention: null, cancellationToken).ConfigureAwait(false);
            if (appState.PendingMutation is not null)
            {
                return new(LauncherBootstrapOutcome.AppMutationPending, appState, launcherState, Failed: null);
            }
        }
        if (appState.PendingActivation is { Phase: VersionActivationPhase.ActiveLaunchRecorded } appGuard)
        {
            appState = VersionActivationPolicy.ClearActiveLaunch(appState, appGuard.CandidateVersion);
            VersionManagerStateSaveResult saved = await _appStateStore.TrySaveAsync(
                appState, cancellationToken).ConfigureAwait(false);
            if (!saved.IsSuccess)
            {
                return new(LauncherBootstrapOutcome.StateUnavailable, appState, launcherState, Failed: null);
            }
        }
        if (pending is { Phase: LauncherActivationPhase.ActiveLaunchRecorded })
        {
            launcherState = launcherState.ClearActiveLaunch(pending.Candidate);
            if (!await TrySaveLauncherStateAsync(appState, launcherState, cancellationToken).ConfigureAwait(false))
            {
                return new(LauncherBootstrapOutcome.StateUnavailable, appState, launcherState, Failed: null);
            }
        }
        return new(LauncherBootstrapOutcome.Ready, appState, launcherState, Failed: null);
    }

    private sealed record ActiveAttemptRecovery(
        LauncherBootstrapOutcome Outcome,
        VersionManagerState AppState,
        LauncherBootstrapState LauncherState,
        ManagedLauncherIdentity? Failed);
}
