// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Persistence;

namespace Nvt.Core.Tests.Launcher.Coordination;

public sealed partial class LauncherBootstrapCoordinatorTests
{
    private sealed class RecordingAppStateStore(VersionManagerState state) : IVersionManagerStateStore
    {
        public (int Attempt, Task Released, TimeProvider Clock)? Contention { get; init; }
        public int UnavailableLeaseAt { get; init; } = int.MaxValue;
        public int FailLoadAfter { get; init; } = int.MaxValue;
        public int FailSaveAt { get; init; } = int.MaxValue;
        public VersionManagerState? StateAfterFirstLoad { get; init; }
        public int LoadCount { get; private set; }
        public int SaveCount { get; private set; }
        public List<TimeSpan> WriterLeaseTimeouts { get; } = [];
        public VersionManagerState ReadyState => StateAfterFirstLoad ?? state;

        public async ValueTask<VersionManagerWriteLeaseResult> TryAcquireWriteLeaseAsync(
            TimeSpan waitTimeout,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            WriterLeaseTimeouts.Add(waitTimeout);
            if (Contention is { } wait && WriterLeaseTimeouts.Count == wait.Attempt)
            {
                try
                {
                    await wait.Released.WaitAsync(waitTimeout, wait.Clock, cancellationToken);
                }
                catch (TimeoutException)
                {
                    // The file-system writer reports a wait that ran out as Busy.
                    return new VersionManagerWriteLeaseResult(VersionManagerWriteLeaseIssue.Busy);
                }
            }
            return WriterLeaseTimeouts.Count == UnavailableLeaseAt
                ? new VersionManagerWriteLeaseResult(VersionManagerWriteLeaseIssue.Unavailable)
                : VersionManagerWriteLeaseTestSupport.Acquired();
        }

        public ValueTask<VersionManagerStateLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LoadCount++;
            VersionManagerState published = LoadCount > 1 && StateAfterFirstLoad is not null
                ? StateAfterFirstLoad
                : state;
            return ValueTask.FromResult(LoadCount > FailLoadAfter
                ? new VersionManagerStateLoadResult(null, VersionManagerStateLoadIssue.Unavailable)
                : new VersionManagerStateLoadResult(published, VersionManagerStateLoadIssue.None));
        }

        public ValueTask SaveAsync(VersionManagerState value, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SaveCount++;
            if (SaveCount == FailSaveAt)
            {
                throw new IOException("Injected application-state power cut.");
            }
            state = value;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class RecordingLauncherStateStore(LauncherBootstrapState? load) : ILauncherBootstrapStateStore
    {
        public int FailSaveAt { get; init; } = int.MaxValue;
        public Action? BeforeLoad { get; set; }
        public LauncherBootstrapStateLoadIssue LoadIssue { get; set; }
        public LauncherBootstrapState? StateAfterFirstLoad { get; init; }
        public LauncherBootstrapState? Current { get; private set; } = load;
        public int LoadCount { get; private set; }
        public int SaveCount { get; private set; }

        public ValueTask<LauncherBootstrapStateLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            BeforeLoad?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            LoadCount++;
            if (LoadIssue != LauncherBootstrapStateLoadIssue.None)
            {
                return ValueTask.FromResult(new LauncherBootstrapStateLoadResult(null, LoadIssue));
            }
            LauncherBootstrapState? published = LoadCount > 1 && StateAfterFirstLoad is not null
                ? StateAfterFirstLoad
                : Current;
            return ValueTask.FromResult(published is null
                ? new LauncherBootstrapStateLoadResult(null, LauncherBootstrapStateLoadIssue.Missing)
                : new LauncherBootstrapStateLoadResult(published, LauncherBootstrapStateLoadIssue.None));
        }

        public ValueTask<LauncherBootstrapStateSaveResult> TrySaveAsync(
            LauncherBootstrapState state,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SaveCount++;
            if (SaveCount == FailSaveAt)
            {
                return ValueTask.FromResult(new LauncherBootstrapStateSaveResult(
                    LauncherBootstrapStateSaveIssue.Unavailable));
            }
            Current = state;
            return ValueTask.FromResult(new LauncherBootstrapStateSaveResult(
                LauncherBootstrapStateSaveIssue.None));
        }
    }
}
