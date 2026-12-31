// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Integration;
using Xunit;
using static Nvt.Core.Tests.Launcher.Integration.VersionManagementExperienceTestSupport;

namespace Nvt.Core.Tests.Launcher.Integration;

public sealed class VersionManagementExperienceLateFailureTests
{
    /// <summary>A source failure that arrives after the caller cancelled must not replace the last result.</summary>
    [Fact]
    public async Task CancelledCatalogCheckKeepsTheLastResultWhenTheReadFailsLate()
    {
        VersionManagerState initial = State(
            [Admission("0.10.5")], active: "0.10.5", lastKnownGood: "0.10.5", source: SourcePath("manual"));
        using var stateStore = new MemoryStateStore(initial);
        var catalogs = new LateFailureCatalogSource(Catalog("0.10.6"));
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"), "managed-root", stateStore, catalogs, new HealthyRepository());

        await AssertCancelledCheckKeepsResultAsync(experience, catalogs.SecondLoadStarted);
    }

    /// <summary>A registry failure that arrives after the caller cancelled must not replace the last result.</summary>
    [Fact]
    public async Task CancelledRegistryCheckKeepsTheLastResultWhenTheReadFailsLate()
    {
        string latest = SourcePath("latest");
        VersionManagerState initial = State(
            [Admission("0.10.5")], active: "0.10.5", lastKnownGood: "0.10.5", source: latest);
        using var stateStore = new MemoryStateStore(initial);
        var registry = new LateFailureRegistry(
            Registry(1, FirstRegistryDigest, (latest, UpdateSourceRegistryEntryStatus.Latest)));
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"), "managed-root", stateStore,
            new LateFailureCatalogSource(Catalog("0.10.6"), failLate: false), new HealthyRepository(), registry);

        await AssertCancelledCheckKeepsResultAsync(experience, registry.SecondLoadStarted);
    }

    private static async Task AssertCancelledCheckKeepsResultAsync(
        VersionManagementExperience experience, TaskCompletionSource secondLoadStarted)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        _ = await experience.InitializeAsync(token);
        VersionManagementSnapshot completed = await experience.CheckAsync(isAutomatic: false, token);
        Assert.Equal(VersionSourceStatus.Connected, completed.SourceStatus);
        using var caller = CancellationTokenSource.CreateLinkedTokenSource(token);

        Task<VersionManagementSnapshot> cancelled = experience.CheckAsync(isAutomatic: false, caller.Token).AsTask();
        await secondLoadStarted.Task.WaitAsync(token);
        await caller.CancelAsync();
        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled.WaitAsync(token));

        VersionManagementSnapshot after = await experience.InitializeAsync(token, isReadOnly: true);
        Assert.Equal(VersionSourceStatus.Connected, after.SourceStatus);
        Assert.Same(completed.Catalog, after.Catalog);
    }

    private static async Task WaitForCancellationAsync(TaskCompletionSource started, CancellationToken cancellationToken)
    {
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenRegistration registration = cancellationToken.Register(cancelled.SetResult);
        started.SetResult();
        await cancelled.Task.ConfigureAwait(false);
    }

    private sealed class LateFailureCatalogSource(UpdateCatalogSnapshot snapshot, bool failLate = true)
        : IRootCatalogSourceTestDouble
    {
        // Guard: Interlocked selects the load that fails after its cancellation.
        private int _loads;
        internal TaskCompletionSource SecondLoadStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask<UpdateCatalogLoadResult> LoadAsync(string sourceRoot, CancellationToken cancellationToken)
        {
            if (failLate && Interlocked.Increment(ref _loads) == 2)
            {
                await WaitForCancellationAsync(SecondLoadStarted, cancellationToken);
                return new(null, UpdateCatalogLoadIssue.SourceUnavailable);
            }
            return new(snapshot, UpdateCatalogLoadIssue.None, new(1, CatalogContentDigest));
        }
    }

    private sealed class LateFailureRegistry(UpdateSourceRegistryLoadResult first) : IUpdateSourceRegistry
    {
        // Guard: Interlocked selects the load that fails after its cancellation.
        private int _loads;
        internal TaskCompletionSource SecondLoadStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async ValueTask<UpdateSourceRegistryLoadResult> LoadAsync(CancellationToken cancellationToken)
        {
            // The first check reads the registry twice: once to select and once before publishing.
            if (Interlocked.Increment(ref _loads) == 3)
            {
                await WaitForCancellationAsync(SecondLoadStarted, cancellationToken);
                return new(null, UpdateSourceRegistryLoadIssue.RegistryUnavailable);
            }
            return first;
        }
    }
}
