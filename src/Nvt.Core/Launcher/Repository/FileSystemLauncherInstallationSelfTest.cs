// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Security.Cryptography;
using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;

namespace Nvt.Core.Launcher.Repository;

/// <summary>Composes existing strict state readers and launcher verification into one read-only query.</summary>
public sealed class FileSystemLauncherInstallationSelfTest : ILauncherInstallationSelfTest
{
    private readonly string _bootstrapFileName;
    private readonly int _maximumBootstrapBytes;
    private readonly string _managedRoot;
    private readonly IVersionManagerStateReader _appStateStore;
    private readonly ILauncherBootstrapStateStore _launcherStateStore;
    private readonly IInstalledLauncherRepository _launcherRepository;

    /// <summary>Creates a read-only query using caller-owned strict state readers and explicit Bootstrap identity.</summary>
    /// <param name="descriptor">The caller's exact Bootstrap filename and application identity.</param>
    /// <param name="maximumBootstrapBytes">The explicit positive Bootstrap byte ceiling, at most 200,000,000.</param>
    /// <param name="managedRoot">The caller's exact installation root.</param>
    /// <param name="appStateStore">The mandatory strict application-state reader.</param>
    /// <param name="launcherStateStore">The mandatory strict launcher-state store, used only for reading.</param>
    /// <param name="launcherRepository">The owner-bound installed-launcher verifier.</param>
    public FileSystemLauncherInstallationSelfTest(
        ProductDescriptor descriptor,
        int maximumBootstrapBytes,
        string managedRoot,
        IVersionManagerStateReader appStateStore,
        ILauncherBootstrapStateStore launcherStateStore,
        IInstalledLauncherRepository launcherRepository)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBootstrapBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maximumBootstrapBytes,
            ManagedImmutableBootstrapIdentity.MaximumExecutableBytes);
        _bootstrapFileName = descriptor.BootstrapExecutableFileName;
        _maximumBootstrapBytes = maximumBootstrapBytes;
        ArgumentException.ThrowIfNullOrWhiteSpace(managedRoot);
        _managedRoot = ManagedRootPathIdentity.Normalize(managedRoot);
        _appStateStore = appStateStore ?? throw new ArgumentNullException(nameof(appStateStore));
        _launcherStateStore = launcherStateStore ?? throw new ArgumentNullException(nameof(launcherStateStore));
        _launcherRepository = launcherRepository ?? throw new ArgumentNullException(nameof(launcherRepository));
    }

    /// <inheritdoc />
    public async ValueTask<LauncherInstallationSelfTestResult> QueryAsync(
        CancellationToken cancellationToken)
    {
        var (activeAdmission, admissionIssue) = await ReadActiveAdmissionAsync(cancellationToken)
            .ConfigureAwait(false);
        if (activeAdmission is not { } app)
        {
            return Failure(admissionIssue);
        }
        var (activeLauncher, launcherIssue) = await ReadActiveLauncherAsync(app.Admission, cancellationToken)
            .ConfigureAwait(false);
        if (activeLauncher is not { } launcher)
        {
            return Failure(launcherIssue);
        }
        var (verifiedLauncher, verificationIssue) = await VerifyActiveLauncherAsync(
            app.Admission, launcher.Identity, cancellationToken).ConfigureAwait(false);
        if (verifiedLauncher is null)
        {
            return Failure(verificationIssue);
        }
        var (bootstrap, bootstrapIssue) = await ObserveBootstrapAsync(cancellationToken).ConfigureAwait(false);
        if (bootstrap is null)
        {
            return Failure(bootstrapIssue);
        }
        bool snapshotStable = await CheckTerminalSnapshotsAsync(
            app.Snapshot, launcher.Snapshot, cancellationToken).ConfigureAwait(false);
        return snapshotStable
            ? new(LauncherInstallationSelfTestIssue.None, bootstrap,
                new ActiveLauncherAdmission(
                    app.Admission,
                    verifiedLauncher.LauncherVersion,
                    verifiedLauncher.ProtocolVersion,
                    verifiedLauncher.ExecutableRelativePath,
                    verifiedLauncher.Size,
                    verifiedLauncher.Sha256))
            : Failure(LauncherInstallationSelfTestIssue.StateChanged);
    }

    private async ValueTask<(
        (ManagedVersionAdmission Admission, VersionManagerState.DurableSnapshotToken Snapshot)? Active,
        LauncherInstallationSelfTestIssue Issue)> ReadActiveAdmissionAsync(CancellationToken cancellationToken)
    {
        VersionManagerStateLoadResult appLoaded = await _appStateStore.LoadAsync(cancellationToken)
            .ConfigureAwait(false);
        if (!appLoaded.IsSuccess || appLoaded.State is not { } appState)
        {
            return (null, Map(appLoaded.Issue));
        }
        if (!appState.IsBoundToManagedRoot(_managedRoot))
        {
            return (null, LauncherInstallationSelfTestIssue.ManagedRootMismatch);
        }
        if (appState.PendingActivation is not null || appState.PendingMutation is not null)
        {
            return (null, LauncherInstallationSelfTestIssue.AppTransactionPending);
        }
        if (appState.ActiveVersion is not { } activeVersion)
        {
            return (null, LauncherInstallationSelfTestIssue.NoActiveVersion);
        }
        ManagedVersionAdmission? admission = appState.Admissions.SingleOrDefault(
            item => item.Version == activeVersion);
        if (admission is null)
        {
            return (null, LauncherInstallationSelfTestIssue.ActiveAdmissionMissing);
        }
        return ((admission, appState.CreateDurableSnapshotToken()), LauncherInstallationSelfTestIssue.None);
    }

    private async ValueTask<(
        (ManagedLauncherIdentity Identity, LauncherBootstrapState.DurableSnapshotToken Snapshot)? Active,
        LauncherInstallationSelfTestIssue Issue)> ReadActiveLauncherAsync(
        ManagedVersionAdmission admission,
        CancellationToken cancellationToken)
    {
        LauncherBootstrapStateLoadResult launcherLoaded = await _launcherStateStore.LoadAsync(
            cancellationToken).ConfigureAwait(false);
        if (!launcherLoaded.IsSuccess || launcherLoaded.State is not { } launcherState)
        {
            return (null, Map(launcherLoaded.Issue));
        }
        if (!launcherState.IsBoundToManagedRoot(_managedRoot))
        {
            return (null, LauncherInstallationSelfTestIssue.ManagedRootMismatch);
        }
        if (launcherState.Pending is not null)
        {
            return (null, LauncherInstallationSelfTestIssue.LauncherActivationPending);
        }
        if (launcherState.Active is not { } activeLauncher || !activeLauncher.MatchesOwner(admission))
        {
            return (null, LauncherInstallationSelfTestIssue.ActiveLauncherMismatch);
        }
        return ((activeLauncher, launcherState.CreateDurableSnapshotToken()), LauncherInstallationSelfTestIssue.None);
    }

    private async ValueTask<(ManagedLauncherIdentity?, LauncherInstallationSelfTestIssue)> VerifyActiveLauncherAsync(
        ManagedVersionAdmission admission,
        ManagedLauncherIdentity activeLauncher,
        CancellationToken cancellationToken)
    {
        InstalledLauncherResult verified = await _launcherRepository.VerifyAsync(
            _managedRoot,
            admission,
            cancellationToken).ConfigureAwait(false);
        if (!verified.IsVerified || verified.Identity is not { } verifiedLauncher)
        {
            return (null, Map(verified.Issue));
        }
        if (verifiedLauncher != activeLauncher)
        {
            return (null, LauncherInstallationSelfTestIssue.ActiveLauncherMismatch);
        }
        return (verifiedLauncher, LauncherInstallationSelfTestIssue.None);
    }

    private async ValueTask<bool> CheckTerminalSnapshotsAsync(
        VersionManagerState.DurableSnapshotToken appSnapshot,
        LauncherBootstrapState.DurableSnapshotToken launcherSnapshot,
        CancellationToken cancellationToken)
    {
        VersionManagerStateLoadResult terminalApp = await _appStateStore.LoadAsync(cancellationToken)
            .ConfigureAwait(false);
        if (!terminalApp.IsSuccess || terminalApp.State is not { } terminalAppState)
        {
            return false;
        }
        LauncherBootstrapStateLoadResult terminalLauncher = await _launcherStateStore.LoadAsync(
            cancellationToken).ConfigureAwait(false);
        return terminalLauncher.IsSuccess &&
            terminalLauncher.State is { } terminalLauncherState &&
            appSnapshot.Matches(terminalAppState.CreateDurableSnapshotToken()) &&
            launcherSnapshot.Matches(terminalLauncherState.CreateDurableSnapshotToken());
    }

    private async ValueTask<(ImmutableBootstrapObservation?, LauncherInstallationSelfTestIssue)>
        ObserveBootstrapAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (!RepositoryPathSafety.TryResolveRelativeFile(
                _managedRoot,
                _bootstrapFileName,
                out string bootstrapPath))
            {
                return (null, LauncherInstallationSelfTestIssue.BootstrapInvalid);
            }
            byte[]? bytes = await RepositoryPathSafety.ReadBoundedFileAsync(
                bootstrapPath,
                _maximumBootstrapBytes,
                cancellationToken).ConfigureAwait(false);
            return bytes is null
                ? (null, LauncherInstallationSelfTestIssue.BootstrapInvalid)
                : (new ImmutableBootstrapObservation(
                    bootstrapPath,
                    bytes.LongLength,
                    Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()),
                    LauncherInstallationSelfTestIssue.None);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (null, LauncherInstallationSelfTestIssue.BootstrapUnavailable);
        }
    }

    private static LauncherInstallationSelfTestResult Failure(
        LauncherInstallationSelfTestIssue issue)
    {
        return new(issue, bootstrap: null, activeLauncher: null);
    }

    private static LauncherInstallationSelfTestIssue Map(VersionManagerStateLoadIssue issue)
    {
        return issue switch
        {
            VersionManagerStateLoadIssue.None => throw new InvalidOperationException(
                "A successful app-state load cannot be mapped to a self-test failure."),
            VersionManagerStateLoadIssue.Missing => LauncherInstallationSelfTestIssue.AppStateMissing,
            VersionManagerStateLoadIssue.Invalid => LauncherInstallationSelfTestIssue.AppStateInvalid,
            VersionManagerStateLoadIssue.Unavailable => LauncherInstallationSelfTestIssue.AppStateUnavailable,
            VersionManagerStateLoadIssue.ManagedRootMismatch =>
                LauncherInstallationSelfTestIssue.ManagedRootMismatch,
            _ => throw new ArgumentOutOfRangeException(nameof(issue)),
        };
    }

    private static LauncherInstallationSelfTestIssue Map(LauncherBootstrapStateLoadIssue issue)
    {
        return issue switch
        {
            LauncherBootstrapStateLoadIssue.None => throw new InvalidOperationException(
                "A successful launcher-state load cannot be mapped to a self-test failure."),
            LauncherBootstrapStateLoadIssue.Missing => LauncherInstallationSelfTestIssue.LauncherStateMissing,
            LauncherBootstrapStateLoadIssue.Invalid => LauncherInstallationSelfTestIssue.LauncherStateInvalid,
            LauncherBootstrapStateLoadIssue.Unavailable => LauncherInstallationSelfTestIssue.LauncherStateUnavailable,
            _ => throw new ArgumentOutOfRangeException(nameof(issue)),
        };
    }

    private static LauncherInstallationSelfTestIssue Map(InstalledLauncherIssue issue)
    {
        return issue switch
        {
            InstalledLauncherIssue.None => throw new InvalidOperationException(
                "A verified launcher cannot be mapped to a self-test failure."),
            InstalledLauncherIssue.Unavailable => LauncherInstallationSelfTestIssue.ActiveLauncherUnavailable,
            InstalledLauncherIssue.InvalidManifest => LauncherInstallationSelfTestIssue.ActiveLauncherInvalid,
            InstalledLauncherIssue.Tampered => LauncherInstallationSelfTestIssue.ActiveLauncherTampered,
            InstalledLauncherIssue.ProtocolMismatch => LauncherInstallationSelfTestIssue.ActiveLauncherProtocolMismatch,
            InstalledLauncherIssue.UnsafePath => LauncherInstallationSelfTestIssue.ActiveLauncherUnsafePath,
            _ => throw new ArgumentOutOfRangeException(nameof(issue)),
        };
    }
}
