// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Integration;
using Xunit;
using static Nvt.Core.Tests.Launcher.Integration.VersionManagementExperienceTestSupport;

namespace Nvt.Core.Tests.Launcher.Integration;

/// <summary>Checks a catalog after another process accepts a newer registry revision.</summary>
public sealed class VersionManagementExperienceSupersededCatalogTests
{
    /// <summary>A version listed only under the older revision is no longer offered or installable.</summary>
    [Fact]
    public async Task NewerRevisionAcceptedElsewhereDropsTheOlderCatalog()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string latest = SourcePath("superseded-catalog");
        using var store = new MemoryStateStore(State([Admission("0.10.5")], "0.10.5", "0.10.5"));
        using VersionManagementExperience first = Window(store, latest, 1, FirstRegistryDigest, "0.10.6");
        using VersionManagementExperience second = Window(store, latest, 2, SecondRegistryDigest, "0.10.7");
        VersionManagementSnapshot offered = await first.CheckAsync(false, token);
        _ = await second.CheckAsync(false, token);

        var installed = await first.InstallAsync(ManagedAppVersion.Parse("0.10.6"), token);

        Assert.NotNull(offered.Catalog);
        Assert.False(installed.Install.IsSuccess);
        Assert.Null(installed.Snapshot.Catalog);
        Assert.Null(installed.Snapshot.VerifiedCandidate);
    }

    private static VersionManagementExperience Window(
        MemoryStateStore store, string source, long revision, string digest, string listed) =>
        VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"), "managed-root", store,
            new PathCatalogSource((source, new(Catalog(listed), UpdateCatalogLoadIssue.None))),
            new HealthyRepository(),
            new SequenceRegistrySource(RegistryWithPublication(listed, 1, CatalogContentDigest, revision, digest,
                (source, UpdateSourceRegistryEntryStatus.Latest))));
}
