// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Security.Cryptography;
using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Coordination;
using Nvt.Core.Launcher.Repository;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Launcher.Contracts;
using Nvt.Core.Tests.Launcher.Coordination;
using Nvt.Core.Tests.Launcher.Verification;
using Xunit;
using static Nvt.Core.Tests.Launcher.Coordination.ManagedMutationTestSupport;

namespace Nvt.Core.Tests.Launcher.Repository;

/// <summary>Exercises two products sharing the Launcher mechanisms on one machine.</summary>
public sealed class SecondApplicationIsolationTests
{
    private static readonly string[] _activationVersions = ["0.10.4", "0.10.5", "0.10.6"];
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static ProductDescriptor SecondProduct { get; } = ContractFixture.CreateDescriptor(
        productId: "SecondApplication", registryId: "second-registry", applicationPath: "SecondApplication.exe",
        launcherPath: "launcher/SecondApplication.Launcher.exe", bootstrapFileName: "SecondApplication.Bootstrap.exe",
        archiveRootName: _ => ContractFixture.Descriptor.GetArchiveRootName(PackageFixture.Version));

    /// <summary>Equal version numbers belong to distinct products, roots and exact installed admissions.</summary>
    [Fact]
    public async Task DistinctProductsInstallSideBySideWithSeparateInventories()
    {
        RepositoryFixture.RequireWindows();
        using var first = new RepositoryFixture();
        using var second = new RepositoryFixture(SecondPackage());
        var secondRepository = SecondRepository(second);

        var firstInstall = await first.InstallAsync();
        var secondInstall = await secondRepository.InstallAsync(second.ManagedRoot, second.SourceRoot,
            second.Package.Candidate, Token);

        Assert.True(firstInstall.IsSuccess, firstInstall.Issue.ToString());
        Assert.True(secondInstall.IsSuccess, secondInstall.Issue.ToString());
        Assert.NotEqual(first.ManagedRoot, second.ManagedRoot);
        Assert.NotEqual(firstInstall.Admission, secondInstall.Admission);
        await AssertHealthyAsync(first.Repository, first.ManagedRoot, firstInstall.Admission!);
        await AssertHealthyAsync(secondRepository, second.ManagedRoot, secondInstall.Admission!);
        Assert.True(File.Exists(first.InstalledPath(ContractFixture.ApplicationPath)));
        Assert.True(File.Exists(second.InstalledPath(SecondProduct.ApplicationExecutableRelativePath)));
        Assert.False(File.Exists(first.InstalledPath(SecondProduct.ApplicationExecutableRelativePath)));
        Assert.False(File.Exists(second.InstalledPath(ContractFixture.ApplicationPath)));
    }

    /// <summary>A live application-state writer does not prevent another product's durable filesystem mutation.</summary>
    [Fact]
    public async Task HeldFirstProductWriterAllowsSecondProductDeleteToCommit()
    {
        using var first = new RepositoryFixture();
        using var second = new RepositoryFixture(SecondPackage());
        var firstAdmission = await first.SeedInstalledAsync();
        var secondAdmission = await second.SeedInstalledAsync();
        using var firstStore = new CoordinationStateStore(InactiveState(first, firstAdmission));
        using var secondStore = new CoordinationStateStore(InactiveState(second, secondAdmission));
        byte[] firstState = CoordinationStateCodec.Encode(firstStore.State);
        string[] firstFiles = await CaptureFilesAsync(first.ManagedRoot);
        using var writer = await firstStore.TryAcquireWriteLeaseAsync(TimeSpan.Zero, Token);
        Assert.True(writer.HoldsStatePath(firstStore.StatePath));
        Assert.False(writer.HoldsStatePath(secondStore.StatePath));
        using var mutation = Mutation(second, secondStore, SecondRepository(second));

        var deleted = await mutation.DeleteAsync(secondAdmission.Version, rollbackLossConfirmed: false, Token);

        Assert.Equal(VersionDeleteOperationIssue.None, deleted.OperationIssue);
        Assert.Equal(ManagedVersionDeleteIssue.None, deleted.RepositoryIssue);
        Assert.False(Directory.Exists(second.VersionRoot));
        Assert.Empty(secondStore.State.Admissions);
        Assert.Null(secondStore.State.PendingMutation);
        Assert.Equal(2, secondStore.SaveCount);
        Assert.True(writer.HoldsStatePath(firstStore.StatePath));
        Assert.Equal(firstState, CoordinationStateCodec.Encode(firstStore.State));
        Assert.Equal(firstFiles, await CaptureFilesAsync(first.ManagedRoot));
    }

    /// <summary>Candidate READY and rollback alter only their own durable state and leave the other fallback protected.</summary>
    [Theory]
    [InlineData(ManagedProcessStartOutcome.Ready, ManagedLauncherOutcome.Ready, "0.10.6", null)]
    [InlineData(ManagedProcessStartOutcome.ReadyTimeout, ManagedLauncherOutcome.RolledBack, "0.10.4", "0.10.6")]
    public async Task ActivationAndRollbackLeaveSecondProductStateAndProtectionUnchanged(
        ManagedProcessStartOutcome start, ManagedLauncherOutcome expected, string active, string? failed)
    {
        using var first = new RepositoryFixture();
        using var second = new RepositoryFixture(SecondPackage());
        using var firstStore = new CoordinationStateStore(ActivationState(first, ContractFixture.Descriptor));
        using var secondStore = new CoordinationStateStore(ActivationState(second, SecondProduct));
        byte[] secondState = CoordinationStateCodec.Encode(secondStore.State);
        var firstRepository = new TraceApplicationRepository(firstStore, ContractFixture.Descriptor);
        using var firstMutation = Mutation(first, firstStore, firstRepository);
        using var secondMutation = Mutation(second, secondStore, new TransactionRepository(secondStore.State.Admissions));
        var before = await secondMutation.DeleteAsync(ManagedAppVersion.Parse("0.10.4"), false, Token);
        Assert.Equal(VersionDeleteOperationIssue.RollbackConfirmationRequired, before.OperationIssue);
        await firstMutation.PrepareActivationAsync(PackageFixture.Version, Token);
        Assert.Equal(PackageFixture.Version, firstStore.State.PendingActivation!.CandidateVersion);
        Assert.Equal(secondState, CoordinationStateCodec.Encode(secondStore.State));
        var process = new TraceApplicationProcess(firstStore);
        process.AtReady = () => process.Outcome = process.Starts.Count == 1 ? start : ManagedProcessStartOutcome.Ready;
        var activation = new ManagedActivationCoordinator(first.ManagedRoot, firstStore, firstRepository, process);

        var result = await activation.RunAsync(Token);

        Assert.Equal(expected, result.Outcome);
        Assert.Equal(active, firstStore.State.ActiveVersion?.ToString());
        Assert.Equal(active, firstStore.State.LastKnownGoodVersion?.ToString());
        Assert.Equal(failed, firstStore.State.FailedActivationVersion?.ToString());
        Assert.Null(firstStore.State.PendingActivation);
        var after = await secondMutation.DeleteAsync(ManagedAppVersion.Parse("0.10.4"), false, Token);
        Assert.Equal(VersionDeleteOperationIssue.RollbackConfirmationRequired, after.OperationIssue);
        Assert.Equal(secondState, CoordinationStateCodec.Encode(secondStore.State));
        Assert.Equal(0, secondStore.SaveCount);
        Assert.All(firstRepository.Leases, lease => Assert.True(lease.Disposed));
    }

    /// <summary>Deletion and same-length executable damage in one root do not change the other's complete installed proof.</summary>
    [Theory]
    [InlineData(true, ManagedVersionDamageReason.MissingFile)]
    [InlineData(false, ManagedVersionDamageReason.ContentMismatch)]
    public async Task RemovingOrDamagingFirstProductLeavesSecondInventoryHealthy(
        bool delete, ManagedVersionDamageReason damage)
    {
        using var first = new RepositoryFixture();
        using var second = new RepositoryFixture(SecondPackage());
        var firstAdmission = await first.SeedInstalledAsync();
        var secondAdmission = await second.SeedInstalledAsync();
        var secondRepository = SecondRepository(second);
        await AssertHealthyAsync(first.Repository, first.ManagedRoot, firstAdmission);
        await AssertHealthyAsync(secondRepository, second.ManagedRoot, secondAdmission);
        string[] secondFiles = await CaptureFilesAsync(second.ManagedRoot);

        await (delete ? DeleteVersionAsync(first, firstAdmission) : DamageExecutableAsync(first));

        var changed = await first.InventoryAsync(firstAdmission);
        Assert.Equal(damage, Assert.Single(changed.Inventory!.Versions).DamageReason);
        await AssertHealthyAsync(secondRepository, second.ManagedRoot, secondAdmission);
        Assert.Equal(secondFiles, await CaptureFilesAsync(second.ManagedRoot));
    }

    /// <summary>The other product's held executable remains valid across deletion or damage in the first root.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RemovingOrDamagingFirstProductLeavesSecondLaunchLeaseHealthy(bool delete)
    {
        RepositoryFixture.RequireWindows();
        using var first = new RepositoryFixture();
        using var second = new RepositoryFixture(SecondPackage());
        var firstAdmission = await first.SeedInstalledAsync();
        var secondAdmission = await second.SeedInstalledAsync();
        var secondRepository = SecondRepository(second);
        var acquired = await secondRepository.AcquireApplicationLaunchLeaseAsync(second.ManagedRoot, secondAdmission, Token);
        using var lease = acquired.Lease;
        Assert.True(acquired.IsAcquired, acquired.Issue.ToString());
        Assert.True(lease!.TryValidateForStart());

        await (delete ? DeleteVersionAsync(first, firstAdmission) : DamageExecutableAsync(first));

        Assert.Equal(second.InstalledPath(SecondProduct.ApplicationExecutableRelativePath), lease.ExecutablePath);
        Assert.True(lease.TryValidateForStart());
        await AssertHealthyAsync(secondRepository, second.ManagedRoot, secondAdmission);
    }

    /// <summary>Real executable custody in A remains healthy while B installs a newer version and deletes its old version.</summary>
    [Fact]
    public async Task LeasedFirstProductDoesNotBlockSecondProductUpdateAndDelete()
    {
        RepositoryFixture.RequireWindows();
        using var first = new RepositoryFixture();
        using var second = new RepositoryFixture(SecondPackage());
        var firstAdmission = await first.SeedInstalledAsync();
        var secondAdmission = await second.SeedInstalledAsync();
        using var secondStore = new CoordinationStateStore(InactiveState(second, secondAdmission));
        var (secondRepository, update) = PrepareSecondUpdate(second);
        using var mutation = Mutation(second, secondStore, secondRepository, update);
        var acquired = await first.Repository.AcquireApplicationLaunchLeaseAsync(first.ManagedRoot, firstAdmission, Token);
        using var lease = acquired.Lease;
        Assert.True(acquired.IsAcquired, acquired.Issue.ToString());
        string[] firstFiles = await CaptureFilesAsync(first.ManagedRoot);

        var installed = await mutation.InstallAsync(update.Version, Token);
        Assert.True(installed.Install.IsSuccess, installed.Install.Issue.ToString());
        var deleted = await mutation.DeleteAsync(secondAdmission.Version, false, Token);

        Assert.Equal(VersionDeleteOperationIssue.None, deleted.OperationIssue);
        Assert.Equal(ManagedVersionDeleteIssue.None, deleted.RepositoryIssue);
        Assert.False(Directory.Exists(second.VersionRoot));
        Assert.False(installed.Install.WasAlreadyInstalled);
        Assert.Equal(installed.Install.Admission, Assert.Single(secondStore.State.Admissions));
        Assert.Null(secondStore.State.PendingMutation);
        await AssertHealthyAsync(secondRepository, second.ManagedRoot, installed.Install.Admission!);
        Assert.True(lease!.TryValidateForStart());
        Assert.Equal(firstFiles, await CaptureFilesAsync(first.ManagedRoot));
    }

    /// <summary>A package that names another product is not installed, even when its files fit this product.</summary>
    [Fact]
    public async Task FirstProductRepositoryRejectsAPackageThatNamesTheSecondProduct()
    {
        RepositoryFixture.RequireWindows();
        var package = PackageFixture.Create(new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [ContractFixture.ApplicationPath] = RepositoryFixture.PortableExecutable(),
        }, project: manifest => manifest with { ProductId = SecondProduct.ProductId });
        using var fixture = new RepositoryFixture(package);

        var installed = await fixture.InstallAsync();

        Assert.Equal(ManagedVersionInstallIssue.InvalidPayload, installed.Issue);
        Assert.False(Directory.Exists(fixture.VersionRoot));
    }

    /// <summary>One product's state pointed at the other product's root does not match what is installed there.</summary>
    [Fact]
    public async Task FirstProductAdmissionDoesNotDeleteTheSecondProductVersion()
    {
        using var first = new RepositoryFixture();
        using var second = new RepositoryFixture(SecondPackage());
        var firstAdmission = await first.SeedInstalledAsync();
        var secondAdmission = await second.SeedInstalledAsync();
        Assert.Equal(firstAdmission.Version, secondAdmission.Version);
        string[] secondFiles = await CaptureFilesAsync(second.ManagedRoot);

        var issue = await first.Repository.DeleteAsync(second.ManagedRoot, firstAdmission, null, Token);

        Assert.Equal(ManagedVersionDeleteIssue.UnsafeTarget, issue);
        Assert.Equal(secondFiles, await CaptureFilesAsync(second.ManagedRoot));
        await AssertHealthyAsync(SecondRepository(second), second.ManagedRoot, secondAdmission);
    }

    /// <summary>A state bound to one product's root is rejected when the coordinator is wired to the other root.</summary>
    [Fact]
    public async Task FirstProductStateIsRejectedAtTheSecondProductRoot()
    {
        using var first = new RepositoryFixture();
        using var second = new RepositoryFixture(SecondPackage());
        var firstAdmission = await first.SeedInstalledAsync();
        await second.SeedInstalledAsync();
        using var firstStore = new CoordinationStateStore(InactiveState(first, firstAdmission));
        string[] secondFiles = await CaptureFilesAsync(second.ManagedRoot);
        using var mutation = Mutation(second, firstStore, first.Repository);

        var deleted = await mutation.DeleteAsync(firstAdmission.Version, false, Token);

        Assert.Equal(VersionDeleteOperationIssue.StateUnavailable, deleted.OperationIssue);
        Assert.Equal(VersionManagerStateLoadIssue.ManagedRootMismatch, deleted.Snapshot.StateIssue);
        Assert.Null(deleted.RepositoryIssue);
        Assert.Equal(0, firstStore.SaveCount);
        Assert.Equal(secondFiles, await CaptureFilesAsync(second.ManagedRoot));
    }

    private static PackageFixture SecondPackage(byte marker = 2) => PackageFixture.Create(
        new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [SecondProduct.ApplicationExecutableRelativePath] = RepositoryFixture.PortableExecutable(marker),
        }, project: manifest => manifest with { ProductId = SecondProduct.ProductId });

    private static FileSystemManagedVersionRepository SecondRepository(RepositoryFixture fixture) =>
        new(SecondProduct, fixture.Package.Policy, fixture.Limits, fixture.Codec);

    private static VersionManagerState InactiveState(RepositoryFixture fixture, ManagedVersionAdmission admission) =>
        VersionManagerState.Create(fixture.SourceRoot, null, null, [admission], null, null, false,
            managedRootIdentity: fixture.ManagedRoot);

    private static VersionManagerState ActivationState(RepositoryFixture fixture, ProductDescriptor product) =>
        VersionManagerState.Create(fixture.SourceRoot, ManagedAppVersion.Parse("0.10.5"), ManagedAppVersion.Parse("0.10.4"),
            _activationVersions.Select(version =>
                new ManagedVersionAdmission(ManagedAppVersion.Parse(version), product.ProductId + "|" + version, Hash)),
            null, null, true, managedRootIdentity: fixture.ManagedRoot,
            sourceRegistryState: new VersionSourceRegistryState(1, Hash, false));

    private static ManagedMutationCoordinator Mutation(RepositoryFixture fixture, CoordinationStateStore store,
        IManagedVersionRepository repository, UpdateCatalogVersionSnapshot? package = null) => new(
            fixture.ManagedRoot, store.StatePath, store, repository,
            new ClearLauncherFence(), new FixedPackageSelection(new([package ?? fixture.Package.Candidate])) { Source = fixture.SourceRoot },
            new RetentionPolicy());

    private static (FileSystemManagedVersionRepository Repository, UpdateCatalogVersionSnapshot Candidate)
        PrepareSecondUpdate(RepositoryFixture fixture)
    {
        var package = SecondPackage(3);
        var candidate = ContractFixture.CreateSnapshot(version: ManagedAppVersion.Parse("0.10.7"),
            packagePath: "packages/second-v0.10.7.zip", packageSize: package.PackageBytes.LongLength,
            packageSha: PackageFixture.Hash(package.PackageBytes), manifestSha: PackageFixture.Hash(package.ManifestBytes));
        string path = Path.Combine(fixture.SourceRoot, candidate.PackagePath.Value!);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        TestFiles.WriteAllBytes(path, package.PackageBytes);
        // The existing synthetic policy admits only these two exact documents, each with its own version facts.
        var manifests = new Dictionary<string, PackageManifest>(StringComparer.Ordinal)
        {
            [fixture.Package.Candidate.ReleaseManifestSha256] = fixture.Package.Manifest with { ProductId = SecondProduct.ProductId },
            [candidate.ReleaseManifestSha256] = package.Manifest with { ProductId = SecondProduct.ProductId, Version = candidate.Version },
        };
        FixturePolicy? policy = null;
        policy = new(fixture.Package.Manifest, _ => manifests.GetValueOrDefault(PackageFixture.Hash(policy!.ObservedBytes!)));
        return (new(SecondProduct, policy, fixture.Limits, fixture.Codec), candidate);
    }

    private static async Task AssertHealthyAsync(FileSystemManagedVersionRepository repository, string root,
        ManagedVersionAdmission admission)
    {
        var result = await repository.InventoryAsync(root, [admission], null, null, null, Token);
        Assert.True(result.IsSuccess, result.Issue.ToString());
        var row = Assert.Single(result.Inventory!.Versions);
        Assert.Equal(admission.Version, row.Version);
        Assert.Equal(admission, row.ObservedAdmission);
        Assert.Equal(ManagedVersionAdmissionState.Admitted, row.AdmissionState);
        Assert.Equal(ManagedVersionIntegrity.Healthy, row.Integrity);
        Assert.Null(row.DamageReason);
    }

    private static async Task DeleteVersionAsync(RepositoryFixture fixture, ManagedVersionAdmission admission)
    {
        Assert.Equal(ManagedVersionDeleteIssue.None,
            await fixture.Repository.DeleteAsync(fixture.ManagedRoot, admission, null, Token));
        Assert.False(Directory.Exists(fixture.VersionRoot));
    }

    private static Task DamageExecutableAsync(RepositoryFixture fixture)
    {
        TestFiles.WriteAllBytes(fixture.InstalledPath(ContractFixture.ApplicationPath), RepositoryFixture.PortableExecutable(9));
        return Task.CompletedTask;
    }

    private static async Task<string[]> CaptureFilesAsync(string root)
    {
        var files = new List<string>();
        foreach (string path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            await using var stream = File.OpenRead(path);
            byte[] digest = await SHA256.HashDataAsync(stream, Token);
            files.Add(Path.GetRelativePath(root, path) + "|" + Convert.ToHexString(digest));
        }
        return [.. files];
    }
}
