// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Files.Windows;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Repository;
using Nvt.Core.Launcher.Setup;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Launcher.Verification;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Repository;

/// <summary>Checks the stable failing-step name that a failed installation returns.</summary>
public sealed class RepositoryFailureDetailTests
{
    /// <summary>A caller that requires a new version names that requirement when the version folder exists.</summary>
    [Fact]
    public async Task RequireNewNamesTheExistingTarget()
    {
        RepositoryFixture.RequireWindows();
        var steps = new List<string>();
        using var fixture = new RepositoryFixture(operations: new RepositoryOperations
        {
            InstallFailed = (step, _) => steps.Add(step),
        });
        Directory.CreateDirectory(fixture.VersionRoot);

        ManagedVersionInstallResult result = await MaterializeAsync(fixture, fixture.Repository, requireNew: true);

        Assert.Equal(ManagedVersionInstallIssue.IdentityConflict, result.Issue);
        Assert.Equal("require-new", result.FailureDetail);
        Assert.Equal("RequireNew", Assert.Single(steps));
    }

    /// <summary>A staging path that cannot hold a version tree names the tree creation step.</summary>
    [Fact]
    public async Task BlockedStagingPathNamesVersionTreeCreation()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        await TestFiles.WriteAllTextAsync(Path.Combine(fixture.ManagedRoot, ".staging"), "file",
            TestContext.Current.CancellationToken);

        ManagedVersionInstallResult result = await fixture.InstallAsync();

        Assert.False(result.IsSuccess);
        Assert.StartsWith("version-tree-creation:", result.FailureDetail, StringComparison.Ordinal);
    }

    /// <summary>A failed cleanup keeps the name of the preparation step that started the failure.</summary>
    [Fact]
    public async Task IncompleteCleanupKeepsThePromotionPreparationStep()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture(operations: new RepositoryOperations
        {
            BeforePackagePromotion = staging => TestFiles.WriteAllText(Path.Combine(staging, "late-child.txt"), "late"),
        });

        ManagedVersionInstallResult result = await fixture.InstallAsync();

        Assert.Equal(ManagedVersionInstallIssue.CleanupIncomplete, result.Issue);
        Assert.Equal("promotion-preparation:Changed", result.FailureDetail);
    }

    /// <summary>A destination that appears before the rename names the rename and its custody issue.</summary>
    [Fact]
    public async Task LateDestinationNamesThePromotionRename()
    {
        RepositoryFixture.RequireWindows();
        string? target = null;
        using var fixture = new RepositoryFixture(operations: new RepositoryOperations
        {
            BeforePackagePromotion = _ => Directory.CreateDirectory(target!),
        });
        target = fixture.VersionRoot;

        ManagedVersionInstallResult result = await fixture.InstallAsync();

        Assert.Equal(ManagedVersionInstallIssue.IdentityConflict, result.Issue);
        Assert.Equal("promotion-rename:Changed", result.FailureDetail);
    }

    /// <summary>A failed rollback keeps the name of the promoted capture that started the failure.</summary>
    [Fact]
    public async Task IncompleteRollbackKeepsThePromotedCaptureStep()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture(operations: new RepositoryOperations
        {
            AfterPromotion = target => TestFiles.WriteAllText(Path.Combine(target, "late-child.txt"), "late"),
        });

        ManagedVersionInstallResult result = await fixture.InstallAsync();

        Assert.Equal(ManagedVersionInstallIssue.CleanupIncomplete, result.Issue);
        Assert.Equal("promoted-capture:Changed", result.FailureDetail);
    }

    /// <summary>A failed cleanup after an exception keeps only the exception type name.</summary>
    [Fact]
    public async Task IncompleteCleanupKeepsTheExceptionTypeName()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture(operations: new RepositoryOperations
        {
            BeforePackagePromotion = staging =>
            {
                TestFiles.WriteAllText(Path.Combine(staging, "late-child.txt"), "late");
                throw new IOException("Injected promotion failure at " + staging);
            },
        });

        ManagedVersionInstallResult result = await fixture.InstallAsync();

        Assert.Equal(ManagedVersionInstallIssue.CleanupIncomplete, result.Issue);
        Assert.Equal("exception:IOException", result.FailureDetail);
    }

    /// <summary>An installed file that is open for writing names the existing capture and its custody issue.</summary>
    [Fact]
    public async Task OpenWriterNamesTheExistingCapture()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        Assert.True((await fixture.InstallAsync()).IsSuccess);
        using var writer = new FileStream(fixture.InstalledPath("README.txt"), FileMode.Open, FileAccess.Write,
            FileShare.ReadWrite | FileShare.Delete);

        ManagedVersionInstallResult result = await fixture.InstallAsync();

        Assert.Equal(ManagedVersionInstallIssue.IdentityConflict, result.Issue);
        Assert.Equal("existing-capture:Contended", result.FailureDetail);
    }

    /// <summary>Changed installed content names the installed verification and its damage reason.</summary>
    [Fact]
    public async Task ChangedContentNamesTheInstalledVerificationDamage()
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        Assert.True((await fixture.InstallAsync()).IsSuccess);
        await File.AppendAllTextAsync(fixture.InstalledPath("README.txt"), "tampered",
            TestContext.Current.CancellationToken);

        ManagedVersionInstallResult result = await fixture.InstallAsync();

        Assert.Equal(ManagedVersionInstallIssue.IdentityConflict, result.Issue);
        Assert.Equal("installed-verification:ContentMismatch", result.FailureDetail);
    }

    /// <summary>An empty directory added during content verification names the topology recheck, also when rollback then fails.</summary>
    [Theory]
    [InlineData(true, ManagedVersionInstallIssue.IdentityConflict)]
    [InlineData(false, ManagedVersionInstallIssue.CleanupIncomplete)]
    public async Task LateDirectoryNamesTheTopologyRecheck(bool alreadyInstalled,
        ManagedVersionInstallIssue expected)
    {
        RepositoryFixture.RequireWindows();
        using var fixture = new RepositoryFixture();
        if (alreadyInstalled)
        {
            Assert.True((await fixture.InstallAsync()).IsSuccess);
        }
        // The content proof counts files only, so only the held topology recheck sees an added empty directory.
        var progress = new VerifiedInstallationAction(() =>
            Directory.CreateDirectory(fixture.InstalledPath("late-directory")));

        ManagedVersionInstallResult result = await MaterializeAsync(fixture,
            fixture.Repository.WithInstallationProgress(progress), requireNew: false);

        Assert.Equal(expected, result.Issue);
        Assert.Equal("topology-recheck", result.FailureDetail);
    }

    private static async Task<ManagedVersionInstallResult> MaterializeAsync(RepositoryFixture fixture,
        FileSystemManagedVersionRepository repository, bool requireNew)
    {
        WindowsStableCustodyIssue issue = WindowsStableRelativeWriteRoot.TryAcquire(fixture.ManagedRoot,
            out WindowsStableRelativeWriteRoot? writeRoot);
        using (writeRoot)
        {
            Assert.Equal(WindowsStableCustodyIssue.None, issue);
            return await repository.MaterializeVerifiedPayloadWithinHeldRootAsync(writeRoot!, fixture.SourceRoot,
                fixture.Package.Candidate, requireNew, TestContext.Current.CancellationToken);
        }
    }

    // Runs once, on the report that completes the installed-payload verification.
    private sealed class VerifiedInstallationAction(Action action) : IProgress<ManagedFirstInstallationProgress>
    {
        public void Report(ManagedFirstInstallationProgress value)
        {
            if (value.Stage == ManagedFirstInstallationProgressStage.VerifyingInstallation && value.Percent == 100)
            {
                action();
            }
        }
    }
}
