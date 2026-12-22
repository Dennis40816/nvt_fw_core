// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Files.Windows;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Recovery;
using Nvt.Core.Launcher.Repository;
using Nvt.Core.Launcher.Setup;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Files;
using Nvt.Core.Tests.Launcher.Contracts;
using Nvt.Core.Tests.Launcher.Repository;
using Nvt.Core.Tests.Launcher.Verification;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Recovery;

/// <summary>Preserves staging swap, nested link and promotion race coverage from the NFC materializer.</summary>
public sealed class ManagedSetupStagingRaceTests
{
    /// <summary>The repository staging child cannot be renamed while its deletion handle is held.</summary>
    [Fact]
    public async Task RepositoryStagingSwapIsBlockedBeforeHeldChildDeletion()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        var repository = new SyntheticRepository(fixture.Admission) { CreateRepositoryStaging = true };
        bool swapBlocked = false;
        var hooks = new ManagedSetupTestHooks
        {
            BeforeRepositoryStagingDelete = staging =>
            {
                try
                {
                    Directory.Move(staging, staging + ".displaced");
                }
                catch (IOException)
                {
                    swapBlocked = true;
                }
            },
        };

        var result = await MaterializeAsync(fixture, repository, hooks);
        using var installation = result.Installation;

        Assert.True(result.IsSuccess, result.Issue.ToString());
        Assert.True(swapBlocked);
    }

    /// <summary>A pre-copy staging swap is blocked and leaves the outside owner's files untouched.</summary>
    [Fact]
    public async Task StagingSwapAttemptBeforeFirstCopyCannotWriteOutsideRoot()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        string outside = Directory.CreateDirectory(Path.Combine(fixture.Parent, "outside")).FullName;
        string sentinel = Path.Combine(outside, "sentinel.txt");
        SetupFixture.Write(sentinel, "outside-owner");
        bool swapBlocked = false;
        var hooks = new ManagedSetupTestHooks
        {
            StagingCustodyAcquired = (stagingRoot, cancellationToken) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    Directory.Delete(stagingRoot);
                    _ = Directory.CreateSymbolicLink(stagingRoot, outside);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    swapBlocked = true;
                }
                return ValueTask.CompletedTask;
            },
        };

        var result = await fixture.MaterializeAsync(hooks);
        using var installation = result.Installation;

        Assert.True(result.IsSuccess, result.Issue.ToString());
        Assert.True(swapBlocked);
        Assert.Equal("outside-owner", await SetupFixture.TextAsync(sentinel));
        Assert.False(File.Exists(Path.Combine(outside, SetupFixture.Layout.DistributionLauncherFileName)));
    }

    /// <summary>A nested link raced into real package extraction prevents outside writes and root promotion.</summary>
    [Fact]
    public async Task RealPackageNestedJunctionRaceFailsClosedWithoutExternalWriteOrPromotion()
    {
        SetupFixture.RequireNative();
        var package = PackageFixture.Create(new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            [ContractFixture.ApplicationPath] = RepositoryFixture.PortableExecutable(),
            ["external-tools/crc-worker/0.1.0/Nfc.CrcWorker.exe"] = [0x4d, 0x5a, 0x02],
        }, includeLauncher: true);
        using var fixture = new SetupFixture(installedPackage: package);
        string outside = Directory.CreateDirectory(Path.Combine(fixture.Parent, "outside")).FullName;
        string sentinel = Path.Combine(outside, "sentinel.txt");
        SetupFixture.Write(sentinel, "outside-owner");
        string probeLink = Path.Combine(fixture.Parent, "probe-link");
        TestSymbolicLinks.CreateDirectoryOrSkip(probeLink, outside);
        Directory.Delete(probeLink);
        bool junctionCreated = false;
        using var repository = new RepositoryFixture(package, operations: new RepositoryOperations
        {
            AfterPackageDirectoryCreated = createdDirectory =>
            {
                if (!string.Equals(Path.GetFileName(createdDirectory), "external-tools", StringComparison.Ordinal))
                {
                    return;
                }
                TestSymbolicLinks.CreateDirectoryOrSkip(Path.Combine(createdDirectory, "crc-worker"), outside);
                junctionCreated = true;
            },
        });
        string packagePath = Path.Combine(fixture.Candidate.Identity.SourceRoot,
            fixture.Candidate.Identity.PackagePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(packagePath)!);
        TestFiles.WriteAllBytes(packagePath, package.PackageBytes);
        var materializer = new FileSystemManagedFirstInstallationRootMaterializer(repository.Repository,
            SetupFixture.Layout, fixture.SeedStore, fixture.Codec, SetupFixture.Ceiling, SetupFixture.Ceiling,
            ManagedImmutableBootstrapIdentity.MaximumExecutableBytes);
        using var payload = new TestPayloadCapture(SetupFixture.PayloadIdentity());

        var result = await materializer.MaterializeAsync(fixture.Root, fixture.StatePath, payload,
            fixture.Candidate, fixture.Seed, TestContext.Current.CancellationToken);
        using var installation = result.Installation;

        Assert.True(junctionCreated);
        Assert.Null(result.Installation);
        Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired, result.Issue);
        Assert.False(Directory.Exists(fixture.Root));
        Assert.Equal("outside-owner", await SetupFixture.TextAsync(sentinel));
        Assert.False(File.Exists(Path.Combine(outside, "0.1.0", "Nfc.CrcWorker.exe")));
        Assert.True(File.Exists(fixture.MarkerPath));
    }

    /// <summary>A contradiction after closed-root verification retains the promoted root and recovery marker.</summary>
    [Fact]
    public async Task PostPromotionContradictionReturnsRecoveryAndRetainsMarker()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        bool proofReached = false;
        var hooks = new ManagedSetupTestHooks
        {
            ClosedRootVerified = (_, _) =>
            {
                proofReached = true;
                throw new IOException("proof changed");
            },
        };

        var result = await fixture.MaterializeAsync(hooks);
        using var installation = result.Installation;

        Assert.True(proofReached);
        Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired, result.Issue);
        Assert.True(Directory.Exists(fixture.Root));
        Assert.True(File.Exists(fixture.MarkerPath));
    }

    /// <summary>Completion holds the exact marker against replacement throughout root revalidation.</summary>
    [Fact]
    public async Task CompletionHoldsExactMarkerWhileRevalidatingRoot()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        bool replacementBlocked = false;
        var repository = new SyntheticRepository(fixture.Admission)
        {
            InventoryObserved = (inventoryCount, _) =>
            {
                // Inventory 1 is the closed-root check after creation, 2 is the bootstrap record, 3 is the completion revalidation.
                if (inventoryCount == 3)
                {
                    try
                    {
                        SetupFixture.Write(fixture.MarkerPath, "replacement");
                    }
                    catch (IOException)
                    {
                        replacementBlocked = true;
                    }
                }
            },
        };
        var result = await MaterializeAsync(fixture, repository, new());
        using var installation = result.Installation!;
        Assert.True(result.IsSuccess, result.Issue.ToString());
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None,
            await installation.RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken));

        var completed = await installation.CompleteAsync(TestContext.Current.CancellationToken);

        Assert.True(replacementBlocked);
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None, completed);
        installation.Dispose();
        Assert.False(File.Exists(fixture.MarkerPath));
    }

    private static async ValueTask<ManagedFirstInstallationMaterializationResult> MaterializeAsync(
        SetupFixture fixture, SyntheticRepository repository, ManagedSetupTestHooks hooks)
    {
        using var payload = new TestPayloadCapture(SetupFixture.PayloadIdentity());
        var materializer = new FileSystemManagedFirstInstallationRootMaterializer(repository, repository.InstallHeldAsync,
            new WindowsStableTreeLimits(10_001, 10_000, 1_000_000_000), SetupFixture.Layout, fixture.SeedStore, fixture.Codec,
            SetupFixture.Ceiling, SetupFixture.Ceiling, ManagedImmutableBootstrapIdentity.MaximumExecutableBytes, hooks);
        return await materializer.MaterializeAsync(fixture.Root, fixture.StatePath, payload,
            fixture.Candidate, fixture.Seed, TestContext.Current.CancellationToken);
    }
}
