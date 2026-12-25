// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Repository;
using Nvt.Core.Tests.Launcher.Contracts;
using Nvt.Core.Tests.Launcher.Verification;
using Xunit;
using TestFiles = Nvt.Core.TestSupport.TestFiles;

namespace Nvt.Core.Tests.Launcher.Repository;

/// <summary>Characterizes closed installation, inventory and exact admitted deletion.</summary>
public sealed class FileSystemManagedVersionRepositoryTests
{
    /// <summary>A malformed ZIP preserves distinct verification and installation failures without a partial target.</summary>
    [Fact]
    public async Task MalformedZipFailsWithoutPartialInstallation()
    {
        var package = PackageFixture.Create(mutatePackage: bytes =>
        {
            Array.Clear(bytes);
            return bytes;
        });
        using var fixture = new RepositoryFixture(package);
        var verified = await fixture.Repository.VerifyPackageAsync(fixture.SourceRoot, package.Candidate,
            TestContext.Current.CancellationToken);
        Assert.False(verified.IsVerified);
        Assert.Equal(ManagedVersionInstallIssue.PackageUnavailable, verified.Issue);
        RepositoryFixture.RequireWindows();
        var installed = await fixture.InstallAsync();
        Assert.False(installed.IsSuccess);
        Assert.Equal(ManagedVersionInstallIssue.InvalidPayload, installed.Issue);
        Assert.False(Directory.Exists(fixture.VersionRoot));
        fixture.AssertEmptyStaging();
    }

    /// <summary>Installation keeps the frozen category for each package read failure kind, with no partial target.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task InstallationKeepsFrozenReadFailureCategories(int kind)
    {
        RepositoryFixture.RequireWindows();
        var package = kind == 1
            ? PackageFixture.Create(mutatePackage: bytes =>
            {
                Array.Clear(bytes);
                return bytes;
            })
            : PackageFixture.Create();
        using var fixture = new RepositoryFixture(package);
        string packagePath = Path.Combine(fixture.SourceRoot,
            Assert.IsType<string>(package.Candidate.PackagePath.Value).Replace('/', Path.DirectorySeparatorChar));
        if (kind == 0)
        {
            // A package whose length differs from the admitted catalog entry is unavailable.
            await File.AppendAllTextAsync(packagePath, "x", TestContext.Current.CancellationToken);
        }
        await using FileStream? held = kind == 2
            ? new FileStream(packagePath, FileMode.Open, FileAccess.Read, FileShare.None)
            : null;
        var installed = await fixture.InstallAsync();

        Assert.False(installed.IsSuccess);
        Assert.Equal(kind switch
        {
            0 => ManagedVersionInstallIssue.PackageUnavailable,
            1 => ManagedVersionInstallIssue.InvalidPayload,
            _ => ManagedVersionInstallIssue.PromotionFailed,
        }, installed.Issue);
        Assert.False(Directory.Exists(fixture.VersionRoot));
        fixture.AssertEmptyStaging();
    }

    /// <summary>A complete installation promotes and later physical content tamper is damaged.</summary>
    [Fact]
    public async Task InstallPromotesClosedPayloadAndInventoryDetectsTamper()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        var installed = await fixture.InstallAsync();
        Assert.True(installed.IsSuccess, installed.Issue.ToString());
        var healthy = await fixture.InventoryAsync(installed.Admission!);
        await File.AppendAllTextAsync(fixture.InstalledPath("README.txt"), "tampered", TestContext.Current.CancellationToken);
        var damaged = await fixture.InventoryAsync(installed.Admission!);
        Assert.False(installed.WasAlreadyInstalled);
        Assert.Null(installed.FailureDetail);
        Assert.Equal(1, healthy.Inventory!.HealthyCount);
        Assert.Equal(1, damaged.Inventory!.DamagedCount);
        Assert.Equal(ManagedVersionDamageReason.ContentMismatch, Assert.Single(damaged.Inventory.Versions).DamageReason);
        fixture.AssertEmptyStaging();
    }

    /// <summary>Only an identical same-version identity is idempotent; changed content cannot overwrite it.</summary>
    [Fact]
    public async Task IdenticalInstallIsIdempotentButChangedIdentityConflicts()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        var first = await fixture.InstallAsync();
        var second = await fixture.InstallAsync();
        var changed = PackageFixture.Create(mutateManifest: bytes => [.. bytes, (byte)' ']);
        string otherSource = fixture.PathFor("other-source");
        string changedPath = Path.Combine(otherSource, Assert.IsType<string>(changed.Candidate.PackagePath.Value));
        Directory.CreateDirectory(Path.GetDirectoryName(changedPath)!);
        await TestFiles.WriteAllBytesAsync(changedPath, changed.PackageBytes, TestContext.Current.CancellationToken);
        var conflict = await new FileSystemManagedVersionRepository(ContractFixture.Descriptor, changed.Policy,
            PackageFixture.FrozenLimits, fixture.Codec).InstallAsync(fixture.ManagedRoot, otherSource, changed.Candidate,
                TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccess, first.Issue.ToString());
        Assert.True(second.IsSuccess, second.Issue.ToString());
        Assert.True(second.WasAlreadyInstalled);
        Assert.Equal(ManagedVersionInstallIssue.IdentityConflict, conflict.Issue);
        Assert.Equal("admission-comparison", conflict.FailureDetail);
        Assert.Null(second.FailureDetail);
        Assert.Equal(first.Admission, second.Admission);
        Assert.Equal(fixture.Package.Files["README.txt"], await TestFiles.ReadAllBytesAsync(fixture.InstalledPath("README.txt"),
            TestContext.Current.CancellationToken));
    }

    /// <summary>Uncommitted self-admission remains an observation rather than committed authority.</summary>
    [Fact]
    public async Task HealthySelfAdmissionWithoutCommittedStateIsOnlyObservedUnadmittedFact()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        var installed = await fixture.InstallAsync();
        var observed = await fixture.Repository.InventoryAsync(fixture.ManagedRoot, [], null, null, null,
            TestContext.Current.CancellationToken);
        var row = Assert.Single(observed.Inventory!.Versions);
        Assert.True(installed.IsSuccess);
        Assert.Equal(ManagedVersionAdmissionState.Unadmitted, row.AdmissionState);
        Assert.Equal(installed.Admission, row.ObservedAdmission);
        Assert.Equal(ManagedVersionIntegrity.Healthy, row.Integrity);
    }

    /// <summary>An unadmitted directory is damaged and a forged deletion cannot remove it.</summary>
    [Fact]
    public async Task UnadmittedDirectoryIsDamagedAndForgedDeleteIsBlocked()
    {
        using var fixture = new RepositoryFixture();
        Directory.CreateDirectory(fixture.VersionRoot);
        await TestFiles.WriteAllTextAsync(fixture.InstalledPath("unknown.txt"), "unknown", TestContext.Current.CancellationToken);
        var observed = await fixture.Repository.InventoryAsync(fixture.ManagedRoot, [], null, null, null,
            TestContext.Current.CancellationToken);
        var deleted = await fixture.Repository.DeleteAsync(fixture.ManagedRoot,
            new(PackageFixture.Version, "forged", new string('a', 64)), null, TestContext.Current.CancellationToken);
        Assert.Equal(ManagedVersionDamageReason.UnexpectedPath, Assert.Single(observed.Inventory!.Versions).DamageReason);
        Assert.Equal(ManagedVersionDeleteIssue.UnsafeTarget, deleted);
        Assert.True(Directory.Exists(fixture.VersionRoot));
    }

    /// <summary>Any enumeration failure discards previously observed facts.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InventoryEnumerationFailureReturnsUnavailableWithoutPartialFacts(bool permissionDenied)
    {
        using var fixture = new RepositoryFixture(operations: new RepositoryOperations
        {
            EnumerateDirectories = _ => permissionDenied
                ? throw new UnauthorizedAccessException("Injected inventory denial.")
                : throw new IOException("Injected inventory read failure."),
        });
        Directory.CreateDirectory(Path.Combine(fixture.ManagedRoot, "versions"));
        var result = await fixture.InventoryAsync(new(PackageFixture.Version, "admission", new string('a', 64)));
        Assert.False(result.IsSuccess);
        Assert.Equal(ManagedVersionInventoryReadIssue.Unavailable, result.Issue);
        Assert.Null(result.Inventory);
    }

    /// <summary>Missing, extra, modified manifest and failed activation retain their exact damage categories.</summary>
    [Theory]
    [InlineData("missing", ManagedVersionDamageReason.MissingFile)]
    [InlineData("extra", ManagedVersionDamageReason.UnexpectedPath)]
    [InlineData("manifest", ManagedVersionDamageReason.ManifestMismatch)]
    [InlineData("failed", ManagedVersionDamageReason.FailedActivation)]
    public async Task InventoryReportsExactDamageReason(string mutation, ManagedVersionDamageReason expected)
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        var installed = await fixture.InstallAsync();
        Assert.True(installed.IsSuccess, installed.Issue.ToString());
        if (mutation == "missing")
        {
            File.Delete(fixture.InstalledPath("README.txt"));
        }
        else if (mutation == "extra")
        {
            await TestFiles.WriteAllTextAsync(fixture.InstalledPath("extra.txt"), "extra", TestContext.Current.CancellationToken);
        }
        else if (mutation == "manifest")
        {
            await File.AppendAllTextAsync(fixture.InstalledPath("RELEASE-MANIFEST.json"), " ", TestContext.Current.CancellationToken);
        }
        var result = await fixture.InventoryAsync(installed.Admission!, mutation == "failed" ? installed.Admission!.Version : null);
        Assert.Equal(expected, Assert.Single(result.Inventory!.Versions).DamageReason);
    }

    /// <summary>Active protection precedes filesystem checks and only the exact non-active admission is deleted.</summary>
    [Fact]
    public async Task DeleteProtectsActiveAndRemovesOnlyExactAdmittedChild()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        var installed = await fixture.InstallAsync();
        Assert.True(installed.IsSuccess, installed.Issue.ToString());
        Assert.Equal(ManagedVersionDeleteIssue.ActiveVersion, await fixture.Repository.DeleteAsync(fixture.ManagedRoot,
            installed.Admission!, installed.Admission!.Version, TestContext.Current.CancellationToken));
        Assert.Equal(ManagedVersionDeleteIssue.UnsafeTarget, await fixture.Repository.DeleteAsync(fixture.ManagedRoot,
            installed.Admission with { AdmissionIdentity = "forged" }, null, TestContext.Current.CancellationToken));
        Assert.True(Directory.Exists(fixture.VersionRoot));
        Assert.Equal(ManagedVersionDeleteIssue.None, await fixture.Repository.DeleteAsync(fixture.ManagedRoot,
            installed.Admission, null, TestContext.Current.CancellationToken));
        Assert.False(Directory.Exists(fixture.VersionRoot));
        Assert.Equal(ManagedVersionDeleteIssue.NotInstalled, await fixture.Repository.DeleteAsync(fixture.ManagedRoot,
            installed.Admission, null, TestContext.Current.CancellationToken));
    }

    /// <summary>A held payload preserves admission so a partial deletion can be retried after release.</summary>
    [Theory]
    [InlineData("README.txt")]
    [InlineData("reference/nested/data.bin")]
    public async Task DeleteStoppedByHeldPayloadPreservesAdmissionAndCanBeRetried(string relativePath)
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        var admission = await fixture.SeedInstalledAsync();
        string admissionPath = fixture.InstalledPath(FileSystemManagedVersionRepository.AdmissionFileName);

        using (var held = new FileStream(fixture.InstalledPath(relativePath), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var first = await fixture.Repository.DeleteAsync(fixture.ManagedRoot, admission, null,
                TestContext.Current.CancellationToken);

            Assert.Equal(ManagedVersionDeleteIssue.DeleteFailed, first);
            Assert.True(File.Exists(admissionPath));
        }

        var retry = await fixture.Repository.DeleteAsync(fixture.ManagedRoot, admission, null,
            TestContext.Current.CancellationToken);

        Assert.Equal(ManagedVersionDeleteIssue.None, retry);
        Assert.False(Directory.Exists(fixture.VersionRoot));
    }

    /// <summary>An empty version directory left by a prior deletion can be removed without admission.</summary>
    [Fact]
    public async Task DeleteRemovesEmptyVersionDirectory()
    {
        using var fixture = new RepositoryFixture();
        Directory.CreateDirectory(fixture.VersionRoot);
        var admission = new ManagedVersionAdmission(PackageFixture.Version, fixture.Package.Candidate.Identity,
            fixture.Package.Candidate.ReleaseManifestSha256);

        var result = await fixture.Repository.DeleteAsync(fixture.ManagedRoot, admission, null,
            TestContext.Current.CancellationToken);

        Assert.Equal(ManagedVersionDeleteIssue.None, result);
        Assert.False(Directory.Exists(fixture.VersionRoot));
    }

    /// <summary>A failed installation names its failing step, which the returned issue does not carry.</summary>
    [Fact]
    public async Task InstallNamesTheFailingStep()
    {
        RepositoryFixture.RequireWindows();
        var steps = new List<string>();
        using var fixture = new RepositoryFixture(operations: new RepositoryOperations
        {
            InstallFailed = (step, detail) => steps.Add(RepositoryCrashTests.DescribeFailedStep(step, detail)),
        });

        var result = await fixture.Repository.InstallAsync(fixture.PathFor("missing"), fixture.SourceRoot,
            fixture.Package.Candidate, TestContext.Current.CancellationToken);

        Assert.Equal(ManagedVersionInstallIssue.PromotionFailed, result.Issue);
        Assert.StartsWith("AcquireManagedRoot: ", Assert.Single(steps), StringComparison.Ordinal);
        Assert.StartsWith("managed-root-capture:", result.FailureDetail, StringComparison.Ordinal);
    }

    /// <summary>An installation stopped by an exception names the source lines that raised it, without a machine path.</summary>
    [Fact]
    public async Task InstallNamesTheLinesOfAnException()
    {
        RepositoryFixture.RequireWindows();
        var steps = new List<string>();
        using var fixture = new RepositoryFixture(operations: new RepositoryOperations
        {
            InstallFailed = (step, detail) => steps.Add(RepositoryCrashTests.DescribeFailedStep(step, detail)),
        });
        string packagePath = Path.Combine(fixture.SourceRoot, fixture.Package.Candidate.PackagePath.Value!);
        using var held = new FileStream(packagePath, FileMode.Open, FileAccess.Read, FileShare.None);

        var result = await fixture.InstallAsync();

        Assert.Equal(ManagedVersionInstallIssue.PromotionFailed, result.Issue);
        string step = Assert.Single(steps);
        Assert.Equal("exception:IOException", result.FailureDetail);
        Assert.StartsWith("IOException: 0x80070020 at ", step, StringComparison.Ordinal);
        Assert.Contains("FileSystemManagedVersionRepository.cs:", step, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.DirectorySeparatorChar, step);
    }

    /// <summary>A missing managed root remains absent rather than being bootstrapped by an update.</summary>
    [Fact]
    public async Task InstallRejectsMissingManagedRootWithoutCreatingResidue()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        string missing = fixture.PathFor("missing");
        var result = await fixture.Repository.InstallAsync(missing, fixture.SourceRoot, fixture.Package.Candidate,
            TestContext.Current.CancellationToken);
        Assert.Equal(ManagedVersionInstallIssue.PromotionFailed, result.Issue);
        Assert.False(Directory.Exists(missing));
    }
}
