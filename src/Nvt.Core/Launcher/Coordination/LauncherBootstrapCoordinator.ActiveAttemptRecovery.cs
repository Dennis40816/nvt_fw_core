// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;

namespace Nvt.Core.Launcher.Coordination;

public sealed partial class LauncherBootstrapCoordinator
{
    private async ValueTask<ActiveAttemptRecovery> RecoverActiveAttemptsAsync(
        VersionManagerState appState,
        LauncherBootstrapState launcherState,
        CancellationToken cancellationToken)
    {
        if (HasConflictingActiveAttempts(appState, launcherState))
        {
            return new(
                LauncherBootstrapOutcome.AppMutationPending,
                appState,
                launcherState,
                Failed: null);
        }
        (VersionManagerState recoveredAppState, ActiveAttemptRecovery? failure) =
            await RecoverAppActiveAttemptAsync(
                appState,
                launcherState,
                cancellationToken).ConfigureAwait(false);
        if (failure is not null)
        {
            return failure;
        }
        return await RecoverLauncherActiveAttemptAsync(
            recoveredAppState,
            launcherState,
            cancellationToken).ConfigureAwait(false);
    }

    private static bool HasConflictingActiveAttempts(
        VersionManagerState appState,
        LauncherBootstrapState launcherState)
    {
        bool appActiveAttempt = appState.PendingActivation is
        {
            Phase: VersionActivationPhase.ActiveLaunchRecorded,
        };
        bool launcherActiveAttempt = launcherState.Pending is
        {
            Phase: LauncherActivationPhase.ActiveLaunchRecorded,
        };
        bool launcherActiveMayOverlapAppRecovery = appState.PendingActivation is null or
        {
            Phase: VersionActivationPhase.CandidateLaunchRecorded or
                VersionActivationPhase.RollbackLaunchRecorded,
        };
        return (appState.PendingMutation is not null && (appActiveAttempt || launcherActiveAttempt)) ||
            (appActiveAttempt && launcherState.Pending is not null) ||
            (launcherActiveAttempt && !launcherActiveMayOverlapAppRecovery);
    }

    private async ValueTask<(VersionManagerState AppState, ActiveAttemptRecovery? Failure)> RecoverAppActiveAttemptAsync(
        VersionManagerState appState,
        LauncherBootstrapState launcherState,
        CancellationToken cancellationToken)
    {
        if (appState.PendingActivation is
            { Phase: VersionActivationPhase.ActiveLaunchRecorded } appGuard)
        {
            ManagedProcessLifetimeStatus lifetime = await _process.GetLifetimeStatusAsync(
                _statePath,
                ManagedProcessLifetimeKind.Application,
                cancellationToken).ConfigureAwait(false);
            if (lifetime != ManagedProcessLifetimeStatus.Exited)
            {
                return (appState, new(
                    LauncherBootstrapOutcome.TerminationUnconfirmed,
                    appState,
                    launcherState,
                    launcherState.Active));
            }
            appState = VersionActivationPolicy.ClearActiveLaunch(
                appState,
                appGuard.CandidateVersion);
            VersionManagerStateSaveResult appSaved = await _appStateStore.TrySaveAsync(
                appState,
                cancellationToken).ConfigureAwait(false);
            if (!appSaved.IsSuccess)
            {
                return (appState, new(
                    LauncherBootstrapOutcome.StateUnavailable,
                    appState,
                    launcherState,
                    Failed: null));
            }
        }
        return (appState, null);
    }

    private async ValueTask<ActiveAttemptRecovery> RecoverLauncherActiveAttemptAsync(
        VersionManagerState appState,
        LauncherBootstrapState launcherState,
        CancellationToken cancellationToken)
    {
        if (launcherState.Pending is
            { Phase: LauncherActivationPhase.ActiveLaunchRecorded } launcherGuard)
        {
            ManagedProcessLifetimeStatus lifetime = await _process.GetLifetimeStatusAsync(
                _statePath,
                ManagedProcessLifetimeKind.Launcher,
                cancellationToken).ConfigureAwait(false);
            if (lifetime != ManagedProcessLifetimeStatus.Exited)
            {
                return new(
                    LauncherBootstrapOutcome.TerminationUnconfirmed,
                    appState,
                    launcherState,
                    launcherGuard.Candidate);
            }
            launcherState = launcherState.ClearActiveLaunch(launcherGuard.Candidate);
            if (!await TrySaveLauncherStateAsync(appState, launcherState, cancellationToken)
                .ConfigureAwait(false))
            {
                return new(
                    LauncherBootstrapOutcome.StateUnavailable,
                    appState,
                    launcherState,
                    Failed: null);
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
