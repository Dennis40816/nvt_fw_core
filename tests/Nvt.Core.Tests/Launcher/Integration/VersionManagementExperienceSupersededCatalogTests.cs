// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Integration;
using Nvt.Core.TestSupport;
using Xunit;
using static Nvt.Core.Tests.Launcher.Integration.VersionManagementExperienceTestSupport;

namespace Nvt.Core.Tests.Launcher.Integration;

/// <summary>Checks completed and pending catalog reads after another window changes registry state.</summary>
public sealed class VersionManagementExperienceSupersededCatalogTests
{
    /// <summary>A version listed only under the older revision is no longer offered or installable.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NewerRevisionAcceptedElsewhereDropsTheOlderCatalog(bool automatic)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string latest = SourcePath("superseded-catalog");
        using var store = new MemoryStateStore(State([Admission("0.10.5")], "0.10.5", "0.10.5"));
        var repository = new HealthyRepository();
        using VersionManagementExperience first = Window(store, latest, 1, FirstRegistryDigest, "0.10.6", repository);
        using VersionManagementExperience second = Window(store, latest, 2, SecondRegistryDigest, "0.10.7", repository);
        VersionManagementSnapshot offered = await first.CheckAsync(automatic, token);
        ManagedAppVersion requested = Assert.Single(offered.Catalog!.Versions).Version;
        VersionManagementSnapshot updated = await second.CheckAsync(false, token);

        VersionInstallOperationResult installed = await first.InstallAsync(requested, token);

        Assert.Equal(automatic, offered.ShouldPromptForUpdate);
        Assert.Equal(offered.State!.UpdateSource, updated.State!.UpdateSource);
        Assert.Equal(2, updated.State!.SourceRegistryState!.AcceptedRevision);
        Assert.Equal(ManagedVersionInstallIssue.PackageUnavailable, installed.Install.Issue);
        Assert.Null(installed.Snapshot.Catalog);
        Assert.Null(installed.Snapshot.VerifiedCandidate);
        Assert.False(installed.Snapshot.ShouldPromptForUpdate);
        Assert.Equal(0, repository.InstallCount);
        Assert.Equal(2, store.SaveCount);
    }

    /// <summary>Resuming the same registry revision invalidates a pending check of the pinned folder.</summary>
    [Fact]
    public async Task ResumeAtSameRevisionRetiresPendingPinnedCheck()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string source = SourcePath("superseded-pin");
        using var store = new MemoryStateStore(State([Admission("0.10.5")], "0.10.5", "0.10.5",
            source, new(1, FirstRegistryDigest, isManualPin: true)));
        var repository = new BlockingFirstVerificationRepository();
        using VersionManagementExperience first = Window(store, source, 1, FirstRegistryDigest, "0.10.6", repository);
        using VersionManagementExperience second = Window(store, source, 1, FirstRegistryDigest, "0.10.6", repository);
        Task<VersionManagementSnapshot> checking = first.CheckAsync(true, token).AsTask();
        VersionManagementSnapshot reloaded;
        try
        {
            await repository.FirstVerificationStarted.Task.WaitAsync(SignalWait.DefaultWatchdog, token);
            _ = await second.ResumeRegistryAsync(token);
            reloaded = await first.InitializeAsync(token, isReadOnly: true);
        }
        finally
        {
            _ = repository.ReleaseFirstVerification.TrySetResult();
        }
        VersionManagementSnapshot retired = await checking;
        VersionInstallOperationResult installed = await first.InstallAsync(ManagedAppVersion.Parse("0.10.6"), token);

        Assert.False(reloaded.State!.SourceRegistryState!.IsManualPin);
        Assert.NotEqual(VersionRegistryStatus.ManualPin, reloaded.RegistryStatus);
        Assert.Null(retired.Catalog);
        Assert.Null(retired.VerifiedCandidate);
        Assert.False(retired.ShouldPromptForUpdate);
        Assert.Equal(ManagedVersionInstallIssue.PackageUnavailable, installed.Install.Issue);
        VersionManagementSnapshot fresh = await first.CheckAsync(true, token);
        Assert.True(fresh.ShouldPromptForUpdate);
    }

    private static VersionManagementExperience Window(
        MemoryStateStore store, string source, long revision, string digest, string listed, IManagedVersionRepository repository) =>
        VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"), "managed-root", store,
            new PathCatalogSource((source, new(Catalog(listed), UpdateCatalogLoadIssue.None))),
            repository,
            new SequenceRegistrySource(RegistryWithPublication(listed, 1, CatalogContentDigest, revision, digest,
                (source, UpdateSourceRegistryEntryStatus.Latest))));
}
