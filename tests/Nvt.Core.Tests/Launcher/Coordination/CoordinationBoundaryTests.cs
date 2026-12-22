// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Setup;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Coordination;

/// <summary>Checks writer contention and the supported READY and seed overrides.</summary>
public sealed class CoordinationBoundaryTests
{
    private static readonly ManagedAppVersion _version = ManagedAppVersion.Parse("1.0.0");
    private static readonly ManagedVersionAdmission _admission = new(_version, "synthetic", new string('a', 64));
    private static readonly ManagedLauncherIdentity _launcher = ManagedLauncherIdentity.Create(CoordinationFixture.Product,
        200_000_000, _version, _admission.AdmissionIdentity, _admission.ReleaseManifestSha256, _version, 1,
        CoordinationFixture.Product.LauncherExecutableRelativePath, 1, new string('b', 64));
    private static readonly ManagedLauncherIdentity[] _launchers = [_launcher];

    /// <summary>The application READY override does not change the activation writer guard.</summary>
    [Theory]
    [InlineData(1L)]
    [InlineData(long.MaxValue)]
    public async Task PositiveReadyOverridesRemainUnchanged(long ticks)
    {
        string root = Path.GetFullPath("synthetic-boundary-root");
        using var app = new CoordinationStateStore(State(root));
        var process = new TraceApplicationProcess(app);
        var repository = new TraceApplicationRepository(app, CoordinationFixture.Product);
        ManagedLauncherResult appResult = await new ManagedActivationCoordinator(root, app, repository, process, TimeSpan.FromTicks(ticks))
            .RunAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ManagedLauncherOutcome.Ready, appResult.Outcome);
        Assert.Equal(TimeSpan.FromTicks(ticks), Assert.Single(process.Deadlines));
        Assert.Equal(ManagedLauncherEntryCoordinator.StartupHangGuard, Assert.Single(app.Waits));
    }

    /// <summary>Only a writer still held at expiry returns Busy, with no launch or journal changes.</summary>
    [Theory]
    [InlineData(59, ManagedLauncherOutcome.Ready, 1)]
    [InlineData(61, ManagedLauncherOutcome.Busy, 0)]
    public async Task ActivationWaitsForWriterUntilGuard(int releaseSeconds, ManagedLauncherOutcome expected, int starts)
    {
        string root = Path.GetFullPath("synthetic-boundary-root");
        VersionManagerState initial = State(root);
        ManualTimeProvider time = new(DateTimeOffset.UnixEpoch);
        using CoordinationStateStore app = new(initial)
        {
            LeaseOperations = VersionManagerWriteLeaseTestSupport.ContendedFor(time, TimeSpan.FromSeconds(releaseSeconds)),
        };
        TraceApplicationProcess process = new(app);
        ManagedActivationCoordinator coordinator = new(root, app,
            new TraceApplicationRepository(app, CoordinationFixture.Product), process);

        ManagedLauncherResult result = await coordinator.RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(starts, process.Starts.Count);
        Assert.Equal(CoordinationStateCodec.Encode(initial), CoordinationStateCodec.Encode(app.State));
    }

    /// <summary>Zero and negative READY overrides fail at the frozen constructor check without acquiring a writer.</summary>
    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(-10_000L)]
    [InlineData(long.MinValue)]
    public void NonpositiveReadyOverridesFailInFrozenOrder(long ticks)
    {
        string root = Path.GetFullPath("synthetic-boundary-root");
        using var app = new CoordinationStateStore(State(root));
        var repo = new TraceApplicationRepository(app, CoordinationFixture.Product);
        var process = new TraceApplicationProcess(app);
        Assert.Equal("_readyDeadline", Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ManagedActivationCoordinator(root, app, repo, process, TimeSpan.FromTicks(ticks))).ParamName);
        Assert.Empty(app.Waits);
        Assert.Equal("stateStore", Assert.Throws<ArgumentNullException>(() =>
            new ManagedActivationCoordinator(root, null!, repo, process, TimeSpan.FromTicks(ticks))).ParamName);
        Assert.Equal("appStateStore", Assert.Throws<ArgumentNullException>(() =>
            new LauncherBootstrapCoordinator(root, app.StatePath, null!, new CoordinationLauncherStateStore(app),
                new TraceLauncherRepository(app, _launchers), new TraceLauncherProcess(app))).ParamName);
    }

    /// <summary>Finite seed writer waits reject zero and negative values before their read-only preflight.</summary>
    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(long.MinValue)]
    public async Task FiniteSeedWriterOverrideMustBePositive(long ticks)
    {
        string root = Path.GetFullPath("synthetic-boundary-root");
        using var app = new CoordinationStateStore(State(root));
        var bootstrapper = new ManagedVersionSeedBootstrapper(root, app, app,
            new TraceApplicationRepository(app, CoordinationFixture.Product));
        ArgumentOutOfRangeException error = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            bootstrapper.EnsureInitializedAsync(TimeSpan.FromTicks(ticks), TestContext.Current.CancellationToken).AsTask());
        Assert.Equal("writerLeaseTimeout", error.ParamName);
        Assert.Empty(app.Trace);
    }

    /// <summary>The smallest positive seed wait and neighbors of 250 ms preserve the supplied override.</summary>
    [Theory]
    [InlineData(1L)]
    [InlineData(2_499_999L)]
    [InlineData(2_500_000L)]
    [InlineData(2_500_001L)]
    [InlineData(long.MaxValue)]
    public async Task PositiveSeedWriterOverridesRemainUnchanged(long ticks)
    {
        string root = Path.GetFullPath("synthetic-boundary-root");
        using var destination = new CoordinationStateStore(State(root));
        destination.LoadIssue = VersionManagerStateLoadIssue.Missing;
        using var seed = new CoordinationStateStore(ManagedVersionSeedPolicy.CreateCanonicalFirstRunSeed(_admission));
        var bootstrapper = new ManagedVersionSeedBootstrapper(root, destination, seed,
            new TraceApplicationRepository(destination, CoordinationFixture.Product));
        Assert.Equal(ManagedVersionSeedOutcome.Seeded, await bootstrapper.EnsureInitializedAsync(
            TimeSpan.FromTicks(ticks), TestContext.Current.CancellationToken));
        Assert.Equal(TimeSpan.FromTicks(ticks), Assert.Single(destination.Waits));
        Assert.Equal(1, destination.SaveCount);
    }

    /// <summary>Canonical seed admission cardinality is fixed at one, with zero and two rejected.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void CanonicalSeedAdmissionCountHasExactBoundary(int count)
    {
        ManagedVersionAdmission second = new(ManagedAppVersion.Parse("1.0.1"), "second", new string('b', 64));
        ManagedVersionAdmission[] admissions = count switch { 0 => [], 1 => [_admission], _ => [_admission, second] };
        VersionManagerState state = VersionManagerState.Create(null, count == 0 ? null : _version, count == 0 ? null : _version,
            admissions, null, null, false);
        Assert.Equal(count == 1, ManagedVersionSeedPolicy.IsCanonicalFirstRunSeed(state));
    }

    /// <summary>The frozen seed inventory accepts exactly one healthy row, with zero and two rejected.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task CanonicalSeedInventoryCountHasExactBoundary(int count)
    {
        string root = Path.GetFullPath("synthetic-boundary-root");
        using var destination = new CoordinationStateStore(State(root)) { LoadIssue = VersionManagerStateLoadIssue.Missing };
        using var seed = new CoordinationStateStore(ManagedVersionSeedPolicy.CreateCanonicalFirstRunSeed(_admission));
        ManagedVersionAdmission second = new(ManagedAppVersion.Parse("1.0.1"), "second", new string('b', 64));
        ManagedVersionAdmission[] admissions = count switch { 0 => [], 1 => [_admission], _ => [_admission, second] };
        ManagedVersionInventory inventory = ManagedVersionInventory.Create(admissions.Select(a => new InstalledVersionSnapshot(
            a.Version, a.AdmissionIdentity, ManagedVersionIntegrity.Healthy, null, a.Version == _version, a.Version == _version,
            ManagedVersionAdmissionState.Admitted, a)));
        var bootstrapper = new ManagedVersionSeedBootstrapper(root, destination, seed, new FixedInventoryRepository(inventory));
        Assert.Equal(count == 1 ? ManagedVersionSeedOutcome.Seeded : ManagedVersionSeedOutcome.DamagedSeedPayload,
            await bootstrapper.EnsureInitializedAsync(TimeSpan.FromMilliseconds(250), TestContext.Current.CancellationToken));
        Assert.Equal(count == 1 ? 1 : 0, destination.SaveCount);
    }

    private sealed class FixedInventoryRepository(ManagedVersionInventory inventory) : IManagedVersionRepository
    {
        public ValueTask<ManagedVersionInventoryReadResult> InventoryAsync(string managedRoot, IReadOnlyList<ManagedVersionAdmission> admissions,
            ManagedAppVersion? activeVersion, ManagedAppVersion? lastKnownGoodVersion, ManagedAppVersion? failedActivationVersion,
            CancellationToken cancellationToken) => ValueTask.FromResult(ManagedVersionInventoryReadResult.Success(inventory));
        public ValueTask<ManagedPackageVerificationResult> VerifyPackageAsync(string sourceRoot, UpdateCatalogVersionSnapshot package,
            CancellationToken cancellationToken) => throw new NotSupportedException();
        public ValueTask<ManagedVersionInstallResult> InstallAsync(string managedRoot, string sourceRoot, UpdateCatalogVersionSnapshot package,
            CancellationToken cancellationToken) => throw new NotSupportedException();
        public ValueTask<ManagedVersionDeleteIssue> DeleteAsync(string managedRoot, ManagedVersionAdmission admission, ManagedAppVersion? activeVersion,
            CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private static VersionManagerState State(string root) => VersionManagerState.Create(null, _version, _version,
        [_admission], null, null, false, managedRootIdentity: root);
}
