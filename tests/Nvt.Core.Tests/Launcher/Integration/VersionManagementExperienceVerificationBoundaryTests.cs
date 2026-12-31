// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Integration;
using Xunit;
using static Nvt.Core.Tests.Launcher.Integration.VersionManagementExperienceTestSupport;

namespace Nvt.Core.Tests.Launcher.Integration;

/// <summary>Tests version management verification boundaries.</summary>
public sealed partial class VersionManagementExperienceVerificationBoundaryTests
{
    /// <summary>A candidate attached to a typed verification failure is never published.</summary>
    [Fact]
    public async Task FailedVerificationWithCandidateNeverPublishesVerifiedCandidate()
    {
        UpdateCatalogSnapshot catalog = Catalog("0.10.6");
        UpdateCatalogVersionSnapshot package = Assert.Single(catalog.Versions);
        var candidate = new VerifiedUpdateCandidate(
            package.Version,
            package.Identity,
            package.ReleaseNotes);
        using var inlineStore1 = new MemoryStateStore(State(
                [Admission("0.10.5")],
                active: "0.10.5",
                lastKnownGood: "0.10.5"));
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"),
            "managed-root",
            inlineStore1,
            new FixedCatalogSource(catalog),
            new HealthyRepository(verificationResult: new(
                candidate,
                ManagedVersionInstallIssue.PackageMismatch)));

        VersionManagementSnapshot snapshot = await experience.CheckAsync(
            isAutomatic: true,
            TestContext.Current.CancellationToken);

        Assert.Equal(VersionSourceStatus.Invalid, snapshot.SourceStatus);
        Assert.Null(snapshot.VerifiedCandidate);
        Assert.False(snapshot.ShouldPromptForUpdate);
    }

    /// <summary>A verified result must retain the exact catalog admission identity.</summary>
    [Fact]
    public async Task VerifiedCandidateMustMatchExactCatalogAdmission()
    {
        UpdateCatalogSnapshot catalog = Catalog("0.10.6");
        UpdateCatalogVersionSnapshot package = Assert.Single(catalog.Versions);
        using var inlineStore2 = new MemoryStateStore(State(
                [Admission("0.10.5")],
                active: "0.10.5",
                lastKnownGood: "0.10.5"));
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"),
            "managed-root",
            inlineStore2,
            new FixedCatalogSource(catalog),
            new HealthyRepository(verificationResult: new(
                new(package.Version, "different-admission", package.ReleaseNotes),
                ManagedVersionInstallIssue.None)));

        VersionManagementSnapshot snapshot = await experience.CheckAsync(
            isAutomatic: true,
            TestContext.Current.CancellationToken);

        Assert.Equal(VersionSourceStatus.Invalid, snapshot.SourceStatus);
        Assert.Null(snapshot.VerifiedCandidate);
        Assert.False(snapshot.ShouldPromptForUpdate);
    }

    /// <summary>A verified result for another version cannot consume the current prompt.</summary>
    [Fact]
    public async Task MismatchedVerifiedVersionNeverPrompts()
    {
        UpdateCatalogSnapshot catalog = Catalog("0.10.6");
        UpdateCatalogVersionSnapshot package = Assert.Single(catalog.Versions);
        using var inlineStore3 = new MemoryStateStore(State(
                [Admission("0.10.5")],
                active: "0.10.5",
                lastKnownGood: "0.10.5"));
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            ManagedAppVersion.Parse("0.10.5"),
            "managed-root",
            inlineStore3,
            new FixedCatalogSource(catalog),
            new HealthyRepository(verificationResult: new(
                new(ManagedAppVersion.Parse("0.10.7"), package.Identity, package.ReleaseNotes),
                ManagedVersionInstallIssue.None)));

        VersionManagementSnapshot snapshot = await experience.CheckAsync(
            isAutomatic: true,
            TestContext.Current.CancellationToken);

        Assert.Equal(VersionSourceStatus.Invalid, snapshot.SourceStatus);
        Assert.Null(snapshot.VerifiedCandidate);
        Assert.False(snapshot.ShouldPromptForUpdate);
    }

    /// <summary>A failed activation stays visible for manual recovery and leaves the prompt for a later release.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedActivationLeavesAutomaticPromptForNextRelease(bool registry)
    {
        string source = SourcePath("failed-activation");
        ManagedVersionAdmission active = Admission("0.10.5");
        UpdateCatalogSnapshot catalog = Catalog("0.10.6");
        UpdateCatalogVersionSnapshot failed = Assert.Single(catalog.Versions);
        using var store = new MemoryStateStore(VersionManagerState.Create(
            source, active.Version, active.Version,
            [active, new(failed.Version, failed.Identity, failed.ReleaseManifestSha256)],
            pendingActivation: null, failed.Version, retentionReviewDue: false, managedRootIdentity: "managed-root"));

        UpdateCatalogSnapshot next = Catalog("0.10.7");
        var latest = (source, UpdateSourceRegistryEntryStatus.Latest);
        UpdateSourceRegistryLoadResult first = Registry(1, FirstRegistryDigest, latest);
        // Registry checks reload both the registry and the catalog under the writer lease.
        using VersionManagementExperience experience = VersionManagementExperienceTestFactory.Create(
            active.Version, "managed-root", store,
            registry ? new SequencePathCatalogSource(source, catalog, catalog, catalog, catalog, next)
                : new SequencePathCatalogSource(source, catalog, catalog, next),
            new HealthyRepository(),
            registry ? new SequenceRegistrySource(first, first, first, first,
                RegistryWithPublication("0.10.7", 1, CatalogContentDigest, 2, SecondRegistryDigest, latest)) : null);

        VersionManagementSnapshot automatic = await experience.CheckAsync(true, TestContext.Current.CancellationToken);
        Assert.Equal(failed.Version, automatic.VerifiedCandidate!.Version);
        Assert.False(automatic.ShouldPromptForUpdate);

        VersionManagementSnapshot manual = await experience.CheckAsync(false, TestContext.Current.CancellationToken);
        Assert.Equal(failed.Version, Assert.Single(manual.Catalog!.Versions).Version);

        VersionManagementSnapshot later = await experience.CheckAsync(true, TestContext.Current.CancellationToken);
        Assert.Equal(ManagedAppVersion.Parse("0.10.7"), later.VerifiedCandidate!.Version);
        Assert.True(later.ShouldPromptForUpdate);
    }
}
