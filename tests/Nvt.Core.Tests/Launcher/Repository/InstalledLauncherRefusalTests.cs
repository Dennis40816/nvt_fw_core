// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Repository;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Files;
using Nvt.Core.Tests.Launcher.Contracts;
using Nvt.Core.Tests.Launcher.Verification;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Repository;

/// <summary>Checks caller-visible refusals for incomplete or unreadable launcher installations.</summary>
public sealed class InstalledLauncherRefusalTests
{
    /// <summary>A missing Bootstrap invalidates the whole observation.</summary>
    [Fact]
    public async Task MissingBootstrapPublishesNoInstallationFacts()
    {
        using var fixture = new SelfTestFixture();
        File.Delete(fixture.BootstrapPath);

        var result = await fixture.Query().QueryAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherInstallationSelfTestIssue.BootstrapInvalid, result.Issue);
        Assert.False(result.IsHealthy);
        Assert.Null(result.Bootstrap);
        Assert.Null(result.ActiveLauncher);
    }

    /// <summary>A Bootstrap held without read sharing is unavailable, rather than invalid.</summary>
    [Fact]
    public async Task LockedBootstrapPublishesNoInstallationFacts()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new SelfTestFixture();
        using var held = new FileStream(fixture.BootstrapPath, FileMode.Open, FileAccess.Read, FileShare.None);

        var result = await fixture.Query().QueryAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherInstallationSelfTestIssue.BootstrapUnavailable, result.Issue);
        Assert.False(result.IsHealthy);
        Assert.Null(result.Bootstrap);
        Assert.Null(result.ActiveLauncher);
    }

    /// <summary>A cancelled query propagates the caller's cancellation without starting state reads.</summary>
    [Fact]
    public async Task CancelledSelfTestPropagatesCancellation()
    {
        using var fixture = new SelfTestFixture();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            fixture.Query().QueryAsync(cancellation.Token).AsTask());

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        Assert.Equal(0, fixture.AppReader.Reads);
        Assert.Equal(0, fixture.LauncherStore.Reads);
    }

    /// <summary>A real repository's missing owner tree becomes ActiveLauncherUnavailable.</summary>
    [Fact]
    public async Task MissingActiveLauncherTreePublishesNoInstallationFacts()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new SelfTestFixture();
        using var repositoryFixture = CreateLauncherFixture();
        var query = new FileSystemLauncherInstallationSelfTest(ContractFixture.Descriptor, 200_000_000,
            fixture.Root, fixture.AppReader, fixture.LauncherStore, CreateRepository(repositoryFixture));

        var result = await query.QueryAsync(TestContext.Current.CancellationToken);

        Assert.Equal(LauncherInstallationSelfTestIssue.ActiveLauncherUnavailable, result.Issue);
        Assert.False(result.IsHealthy);
        Assert.Null(result.Bootstrap);
        Assert.Null(result.ActiveLauncher);
    }

    /// <summary>Acquiring from an absent installation root returns no identity or executable lease.</summary>
    [Fact]
    public async Task MissingInstallationRootRefusesLaunchLease()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = CreateLauncherFixture();
        var admission = await fixture.SeedInstalledAsync();
        string missingRoot = fixture.PathFor("missing");

        var result = await CreateRepository(fixture).AcquireLaunchLeaseAsync(missingRoot, admission,
            TestContext.Current.CancellationToken);
        using var lease = result.Lease;

        Assert.Equal(InstalledLauncherIssue.Unavailable, result.Issue);
        Assert.False(result.IsAcquired);
        Assert.Null(result.Identity);
        Assert.Null(lease);
        Assert.False(Directory.Exists(missingRoot));
    }

    /// <summary>Empty, truncated JSON and oversized release metadata cannot supply a launcher identity.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(1_048_577)]
    public async Task UnusableReleaseManifestRefusesVerification(int length)
    {
        RepositoryFixture.RequireWindows();
        using var fixture = CreateLauncherFixture();
        var admission = await fixture.SeedInstalledAsync();
        using (var output = new FileStream(fixture.InstalledPath("RELEASE-MANIFEST.json"),
            FileMode.Open, FileAccess.Write, FileShare.None))
        {
            output.SetLength(length);
        }

        var result = await CreateRepository(fixture).VerifyAsync(fixture.ManagedRoot, admission,
            TestContext.Current.CancellationToken);

        Assert.Equal(InstalledLauncherIssue.InvalidManifest, result.Issue);
        Assert.False(result.IsVerified);
        Assert.Null(result.Identity);
    }

    /// <summary>A launcher held without sharing makes its installation unavailable.</summary>
    [Fact]
    public async Task LockedLauncherRefusesVerification()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = CreateLauncherFixture();
        var admission = await fixture.SeedInstalledAsync();
        using var held = new FileStream(fixture.InstalledPath(ContractFixture.LauncherPath),
            FileMode.Open, FileAccess.Read, FileShare.None);

        var result = await CreateRepository(fixture).VerifyAsync(fixture.ManagedRoot, admission,
            TestContext.Current.CancellationToken);

        Assert.Equal(InstalledLauncherIssue.Unavailable, result.Issue);
        Assert.False(result.IsVerified);
        Assert.Null(result.Identity);
    }

    /// <summary>A file where the version directory belongs is an unsafe installation path.</summary>
    [Fact]
    public async Task VersionDirectoryReplacedByFileRefusesVerification()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = CreateLauncherFixture();
        var admission = await fixture.SeedInstalledAsync();
        Directory.Move(fixture.VersionRoot, fixture.PathFor("saved-version"));
        TestFiles.WriteAllText(fixture.VersionRoot, "file");

        var result = await CreateRepository(fixture).VerifyAsync(fixture.ManagedRoot, admission,
            TestContext.Current.CancellationToken);

        Assert.Equal(InstalledLauncherIssue.UnsafePath, result.Issue);
        Assert.False(result.IsVerified);
        Assert.Null(result.Identity);
    }

    /// <summary>A redirected installation root cannot confer launcher identity through its target.</summary>
    [Fact]
    public async Task RedirectedInstallationRootRefusesVerification()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = CreateLauncherFixture();
        var admission = await fixture.SeedInstalledAsync();
        string linkedRoot = fixture.PathFor("linked");
        TestSymbolicLinks.CreateDirectoryOrSkip(linkedRoot, fixture.ManagedRoot);

        var result = await CreateRepository(fixture).VerifyAsync(linkedRoot, admission,
            TestContext.Current.CancellationToken);

        Assert.Equal(InstalledLauncherIssue.UnsafePath, result.Issue);
        Assert.False(result.IsVerified);
        Assert.Null(result.Identity);
    }

    /// <summary>A missing declared launcher fails closed before executable lease creation.</summary>
    [Fact]
    public async Task MissingLauncherRefusesLaunchLease()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = CreateLauncherFixture();
        var admission = await fixture.SeedInstalledAsync();
        File.Delete(fixture.InstalledPath(ContractFixture.LauncherPath));

        var result = await CreateRepository(fixture).AcquireLaunchLeaseAsync(fixture.ManagedRoot, admission,
            TestContext.Current.CancellationToken);
        using var lease = result.Lease;

        Assert.Equal(InstalledLauncherIssue.Tampered, result.Issue);
        Assert.False(result.IsAcquired);
        Assert.Null(result.Identity);
        Assert.Null(lease);
    }

    /// <summary>Different launcher bytes, with equal or different length, cannot acquire a launch lease.</summary>
    [Theory]
    [InlineData(128)]
    [InlineData(129)]
    public async Task ChangedLauncherRefusesLaunchLease(int length)
    {
        RepositoryFixture.RequireWindows();
        using var fixture = CreateLauncherFixture();
        var admission = await fixture.SeedInstalledAsync();
        string executable = fixture.InstalledPath(ContractFixture.LauncherPath);
        TestFiles.WriteAllBytes(executable, RepositoryFixture.PortableExecutable(9));
        using (var output = new FileStream(executable, FileMode.Open, FileAccess.Write, FileShare.None))
        {
            output.SetLength(length);
        }

        var result = await CreateRepository(fixture).AcquireLaunchLeaseAsync(fixture.ManagedRoot, admission,
            TestContext.Current.CancellationToken);
        using var lease = result.Lease;

        Assert.Equal(InstalledLauncherIssue.Tampered, result.Issue);
        Assert.False(result.IsAcquired);
        Assert.Null(result.Identity);
        Assert.Null(lease);
        using var released = new FileStream(executable, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.True(released.CanWrite);
    }

    /// <summary>Cancellation during manifest admission propagates and releases the captured tree.</summary>
    [Fact]
    public async Task CancelledLauncherVerificationPropagatesCancellation()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = CreateLauncherFixture();
        var admission = await fixture.SeedInstalledAsync();
        using var cancellation = new CancellationTokenSource();
        fixture.Package.Policy.BeforeProjection = cancellation.Cancel;

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateRepository(fixture).VerifyAsync(fixture.ManagedRoot, admission, cancellation.Token).AsTask());

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        using var released = new FileStream(fixture.InstalledPath(ContractFixture.LauncherPath),
            FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.True(released.CanWrite);
    }

    private static RepositoryFixture CreateLauncherFixture()
    {
        byte[] launcher = RepositoryFixture.PortableExecutable(2);
        return new(PackageFixture.Create(new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [ContractFixture.ApplicationPath] = RepositoryFixture.PortableExecutable(),
            [ContractFixture.LauncherPath] = launcher,
        }, project: manifest => manifest with
        {
            Launcher = new(PackageFixture.Version, 1, ContractFixture.LauncherPath,
                launcher.LongLength, PackageFixture.Hash(launcher)),
        }));
    }

    private static FileSystemInstalledLauncherRepository CreateRepository(RepositoryFixture fixture) =>
        new(ContractFixture.Descriptor, fixture.Package.Policy, fixture.Limits, fixture.Codec);
}
