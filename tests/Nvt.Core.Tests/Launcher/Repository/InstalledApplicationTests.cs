// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Repository;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Launcher.Contracts;
using Nvt.Core.Tests.Launcher.Verification;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Repository;

/// <summary>Exercises descriptor-bound executable custody and product-independent installed metadata.</summary>
public sealed class InstalledApplicationTests
{
    /// <summary>The verified application cannot be replaced until its exact repository lease is disposed.</summary>
    [Fact]
    public async Task AcquiredApplicationLeaseDeniesExecutableSwapUntilReleased()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        var installed = await fixture.InstallAsync();
        Assert.True(installed.IsSuccess, installed.Issue.ToString());
        var acquired = await fixture.Repository.AcquireApplicationLaunchLeaseAsync(fixture.ManagedRoot, installed.Admission!,
            TestContext.Current.CancellationToken);
        using var lease = Assert.IsAssignableFrom<IManagedExecutableLaunchLease>(acquired.Lease);
        Assert.True(acquired.IsAcquired, acquired.Issue.ToString());
        string executable = fixture.InstalledPath(ContractFixture.ApplicationPath);
        Assert.Equal(executable, lease.ExecutablePath);
        Assert.Throws<IOException>(() => TestFiles.Move(executable, executable + ".displaced"));
        Assert.Throws<IOException>(() => TestFiles.WriteAllBytes(executable, RepositoryFixture.PortableExecutable(9), FileShare.Read));
        Assert.True(lease.TryValidateForStart());
        lease.Dispose();
        TestFiles.Move(executable, executable + ".displaced");
        TestFiles.Move(executable + ".displaced", executable);
        Assert.True(File.Exists(executable));
    }

    /// <summary>A child inserted between complete proof and leaf admission fails final closed-tree validation.</summary>
    [Fact]
    public async Task AddedChildAfterApplicationProofFailsClosedAndReleasesCustody()
    {
        RepositoryFixture.RequireWindows();
        string? child = null;
        using var fixture = new RepositoryFixture(operations: new RepositoryOperations
        {
            BeforeLeaseCreation = () => TestFiles.WriteAllText(child!, "foreign"),
        });
        var admission = await fixture.SeedInstalledAsync();
        child = fixture.InstalledPath("unexpected.dll");
        var acquired = await fixture.Repository.AcquireApplicationLaunchLeaseAsync(fixture.ManagedRoot, admission,
            TestContext.Current.CancellationToken);
        Assert.False(acquired.IsAcquired);
        Assert.Null(acquired.Lease);
        Assert.Equal(ManagedExecutableLaunchIssue.UnsafePath, acquired.Issue);
        File.Delete(child);
        TestFiles.Move(fixture.InstalledPath(ContractFixture.ApplicationPath), fixture.InstalledPath("released.exe"));
    }

    /// <summary>A second synthetic application supplies every identity and presentation path explicitly.</summary>
    [Theory]
    [InlineData("Synthetic Editor", "SyntheticEditor.exe")]
    [InlineData("Synthetic Inspector", "bin/SyntheticInspector.exe")]
    public async Task SecondApplicationExposesItsInstalledVersionIdentityAndShortcutMetadata(string productId, string application)
    {
        RepositoryFixture.RequireWindows();
        var descriptor = ContractFixture.CreateDescriptor(productId: productId, registryId: "second-registry",
            applicationPath: application, launcherPath: "launcher/SecondApplication.Launcher.exe",
            bootstrapFileName: "SecondApplication.Bootstrap.exe",
            archiveRootName: ContractFixture.Descriptor.GetArchiveRootName);
        var package = PackageFixture.Create(new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [application] = RepositoryFixture.PortableExecutable(),
        }, project: projection => projection with { ProductId = descriptor.ProductId });
        using var fixture = new RepositoryFixture(package);
        var repository = new FileSystemManagedVersionRepository(descriptor, package.Policy, PackageFixture.FrozenLimits, fixture.Codec);
        var installed = await repository.InstallAsync(fixture.ManagedRoot, fixture.SourceRoot, package.Candidate,
            TestContext.Current.CancellationToken);
        Assert.True(installed.IsSuccess, installed.Issue.ToString());
        string stableEntry = Path.Combine(fixture.ManagedRoot, descriptor.BootstrapExecutableFileName);
        var metadata = await repository.ReadInstalledApplicationAsync(fixture.ManagedRoot, installed.Admission!,
            productId + " Display", stableEntry, application, TestContext.Current.CancellationToken);
        Assert.NotNull(metadata);
        Assert.Equal(PackageFixture.Version, metadata.Version);
        Assert.Equal(productId, metadata.ProductId);
        Assert.Equal(productId + " Display", metadata.DisplayName);
        Assert.Equal(fixture.InstalledPath(application), metadata.ExecutablePath);
        Assert.Equal(stableEntry, metadata.LaunchEntryPoint);
        Assert.Equal(metadata.ExecutablePath, metadata.IconPath);
    }

    /// <summary>Shortcut presentation paths remain explicit and cannot escape the verified payload.</summary>
    [Theory]
    [InlineData("relative-entry", "README.txt")]
    [InlineData("absolute-entry", "../escape.ico")]
    [InlineData("absolute-entry", "icon:stream")]
    public async Task ShortcutMetadataRejectsUnsafePresentationPaths(string entryKind, string icon)
    {
        using var fixture = new RepositoryFixture();
        var admission = new ManagedVersionAdmission(PackageFixture.Version, "admission", new string('a', 64));
        string entry = entryKind == "relative-entry" ? "relative.exe" : fixture.PathFor("entry.exe");
        await Assert.ThrowsAsync<ArgumentException>(async () => await fixture.Repository.ReadInstalledApplicationAsync(
            fixture.ManagedRoot, admission, "Application", entry, icon, TestContext.Current.CancellationToken));
    }

    /// <summary>Unknown versions and mismatched admission identities expose no inferred installation.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnavailableInstalledMetadataFailsClosed(bool unknownVersion)
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        var admission = await fixture.SeedInstalledAsync();
        var requested = new ManagedVersionAdmission(unknownVersion ? ManagedAppVersion.Parse("9.9.9") : admission.Version,
            "unadmitted", admission.ReleaseManifestSha256);

        Assert.Null(await fixture.Repository.ReadInstalledApplicationAsync(fixture.ManagedRoot, requested,
            "Application", fixture.PathFor("entry.exe"), ContractFixture.ApplicationPath, TestContext.Current.CancellationToken));
        using var released = new FileStream(fixture.InstalledPath(ContractFixture.ApplicationPath),
            FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.True(released.CanWrite);
    }

    /// <summary>Failed content proof returns no metadata and releases all executable custody.</summary>
    [Fact]
    public async Task UnhealthyInstalledMetadataFailsClosed()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        var admission = await fixture.SeedInstalledAsync();
        TestFiles.WriteAllBytes(fixture.InstalledPath("README.txt"), [9]);

        Assert.Null(await fixture.Repository.ReadInstalledApplicationAsync(fixture.ManagedRoot, admission,
            "Application", fixture.PathFor("entry.exe"), ContractFixture.ApplicationPath, TestContext.Current.CancellationToken));
        using var released = new FileStream(fixture.InstalledPath(ContractFixture.ApplicationPath),
            FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.True(released.CanWrite);
    }

    /// <summary>Missing presentation content after successful acquisition returns no fallback and releases custody.</summary>
    [Fact]
    public async Task MissingIconReleasesInstalledMetadataCustody()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        var admission = await fixture.SeedInstalledAsync();

        Assert.Null(await fixture.Repository.ReadInstalledApplicationAsync(fixture.ManagedRoot, admission,
            "Application", fixture.PathFor("entry.exe"), "absent.ico", TestContext.Current.CancellationToken));
        using var released = new FileStream(fixture.InstalledPath(ContractFixture.ApplicationPath),
            FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.True(released.CanWrite);
    }

    /// <summary>Mandatory presentation is rejected without manufacturing names or acquiring executable custody.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public async Task MissingDisplayNamePropagatesArgumentFailure(string? displayName)
    {
        using var fixture = new RepositoryFixture();
        var admission = await fixture.SeedInstalledAsync();

        var exception = await Assert.ThrowsAnyAsync<ArgumentException>(() => fixture.Repository.ReadInstalledApplicationAsync(
            fixture.ManagedRoot, admission, displayName!, fixture.PathFor("entry.exe"), ContractFixture.ApplicationPath,
            TestContext.Current.CancellationToken).AsTask());

        Assert.Equal("displayName", exception.ParamName);
        using var released = new FileStream(fixture.InstalledPath(ContractFixture.ApplicationPath),
            FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.True(released.CanWrite);
    }

    /// <summary>Outer launcher acquisition hashes its own executable; full application activation rechecks all members.</summary>
    [Fact]
    public async Task InstalledLauncherLeasePreservesSeparateApplicationContentProof()
    {
        RepositoryFixture.RequireWindows();
        byte[] launcherBytes = RepositoryFixture.PortableExecutable(2);
        var package = PackageFixture.Create(new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [ContractFixture.ApplicationPath] = RepositoryFixture.PortableExecutable(),
            [ContractFixture.LauncherPath] = launcherBytes,
            ["README.txt"] = "readme"u8.ToArray(),
        }, project: manifest => manifest with
        {
            Launcher = new(PackageFixture.Version, 1, ContractFixture.LauncherPath,
                launcherBytes.LongLength, PackageFixture.Hash(launcherBytes)),
        });
        using var fixture = new RepositoryFixture(package);
        var admission = await fixture.SeedInstalledAsync();
        var launcherRepository = new FileSystemInstalledLauncherRepository(ContractFixture.Descriptor, package.Policy,
            PackageFixture.FrozenLimits, fixture.Codec);
        var verified = await launcherRepository.VerifyAsync(fixture.ManagedRoot, admission, TestContext.Current.CancellationToken);
        Assert.True(verified.IsVerified, verified.Issue.ToString());
        Assert.True(verified.Identity!.MatchesOwner(admission));
        await TestFiles.WriteAllTextAsync(fixture.InstalledPath("README.txt"), "changed", TestContext.Current.CancellationToken);
        var acquired = await launcherRepository.AcquireLaunchLeaseAsync(fixture.ManagedRoot, admission, TestContext.Current.CancellationToken);
        using var lease = acquired.Lease;
        Assert.True(acquired.IsAcquired, acquired.Issue.ToString());
        Assert.Equal(verified.Identity, acquired.Identity);
        Assert.True(lease!.TryValidateForStart());
        lease.Dispose();
        Assert.Equal(InstalledLauncherIssue.Tampered,
            (await launcherRepository.VerifyAsync(fixture.ManagedRoot, admission, TestContext.Current.CancellationToken)).Issue);
        Assert.Equal(ManagedExecutableLaunchIssue.Tampered,
            (await fixture.Repository.AcquireApplicationLaunchLeaseAsync(fixture.ManagedRoot, admission,
                TestContext.Current.CancellationToken)).Issue);
    }
}
