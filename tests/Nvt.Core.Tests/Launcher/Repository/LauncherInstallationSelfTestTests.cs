// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Activation;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Repository;
using Nvt.Core.Tests.Files;
using Nvt.Core.Tests.Launcher.Activation;
using Nvt.Core.Tests.Launcher.Contracts;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Repository;

/// <summary>Characterizes the read-only installation query and exact terminal snapshot checks.</summary>
public sealed class LauncherInstallationSelfTestTests
{
    /// <summary>A healthy query observes the Bootstrap and exact active launcher without writing any state.</summary>
    [Fact]
    public async Task HealthyQueryPreservesExactOwnerAndPerformsNoWrites()
    {
        using var fixture = new SelfTestFixture();
        var result = await fixture.Query().QueryAsync(TestContext.Current.CancellationToken);
        Assert.True(result.IsHealthy, result.Issue.ToString());
        Assert.Equal(fixture.Identity.OwnerAdmissionIdentity, result.ActiveLauncher!.OwnerAdmission.AdmissionIdentity);
        Assert.Equal(fixture.Identity.LauncherVersion, result.ActiveLauncher.LauncherVersion);
        Assert.Equal(fixture.BootstrapPath, result.Bootstrap!.Path);
        Assert.Equal(3, result.Bootstrap.Size);
        Assert.Equal(2, fixture.AppReader.Reads);
        Assert.Equal(2, fixture.LauncherStore.Reads);
        Assert.Equal(0, fixture.LauncherStore.Writes);
    }

    /// <summary>A healthy query reports the observed Bootstrap digest and the verified launcher's executable facts.</summary>
    [Fact]
    public async Task HealthyQueryReportsTheExecutableFacts()
    {
        using var fixture = new SelfTestFixture();

        var result = await fixture.Query().QueryAsync(TestContext.Current.CancellationToken);

        // SHA-256 of the fixture's Bootstrap bytes 01 02 03.
        Assert.Equal("039058c6f2c0cb492c533b0a4d14ef77cc0f78abccced5287d84a1a2011cfb81", result.Bootstrap!.Sha256);
        Assert.Equal(fixture.Identity.ProtocolVersion, result.ActiveLauncher!.ProtocolVersion);
        Assert.Equal(fixture.Identity.ExecutableRelativePath, result.ActiveLauncher.ExecutableRelativePath);
        Assert.Equal(fixture.Identity.Size, result.ActiveLauncher.Size);
        Assert.Equal(fixture.Identity.Sha256, result.ActiveLauncher.Sha256);
    }

    /// <summary>An install still in progress prevents a healthy result for the current version.</summary>
    [Fact]
    public async Task PendingAppInstallPublishesNoFacts()
    {
        using var fixture = new SelfTestFixture();
        var candidate = ActivationFixture.Admission(ContractFixture.App101);
        var pending = fixture.AppReader.Initial.State!.WithPendingMutation(new(ManagedVersionMutationKind.Install, candidate));
        fixture.AppReader.Initial = new(pending, VersionManagerStateLoadIssue.None);

        await AssertQueryFailureAsync(fixture, LauncherInstallationSelfTestIssue.AppTransactionPending);
    }

    /// <summary>An installed update must finish activation before the self-test can report success.</summary>
    [Fact]
    public async Task PendingAppActivationPublishesNoFacts()
    {
        using var fixture = new SelfTestFixture();
        var installed = fixture.WithUpdateInstalled(fixture.Admission.Version);
        var pending = VersionActivationPolicy.BeginActivation(installed, ContractFixture.App101);
        fixture.AppReader.Initial = new(pending, VersionManagerStateLoadIssue.None);

        await AssertQueryFailureAsync(fixture, LauncherInstallationSelfTestIssue.AppTransactionPending);
    }

    /// <summary>A requested launcher switch takes precedence over the prior launcher's stale owner.</summary>
    [Fact]
    public async Task PendingLauncherActivationPublishesNoFacts()
    {
        using var fixture = new SelfTestFixture();
        fixture.AppReader.Initial = new(fixture.WithUpdateInstalled(ContractFixture.App101), VersionManagerStateLoadIssue.None);
        var candidate = ActivationFixture.CreateLauncher(ContractFixture.App101);
        fixture.LauncherStore.Initial = new(fixture.LauncherStore.Initial.State!.Begin(candidate),
            LauncherBootstrapStateLoadIssue.None);

        await AssertQueryFailureAsync(fixture, LauncherInstallationSelfTestIssue.LauncherActivationPending);
    }

    /// <summary>The recorded and verified launcher still belong to the prior application after an interrupted upgrade.</summary>
    [Fact]
    public async Task DifferentActiveAppAdmissionPublishesNoFacts()
    {
        using var fixture = new SelfTestFixture();
        fixture.AppReader.Initial = new(fixture.WithUpdateInstalled(ContractFixture.App101), VersionManagerStateLoadIssue.None);

        await AssertQueryFailureAsync(fixture, LauncherInstallationSelfTestIssue.ActiveLauncherMismatch);
    }

    /// <summary>A verified launcher with the right owner and version must also match the committed executable.</summary>
    [Fact]
    public async Task DifferentVerifiedLauncherDigestPublishesNoFacts()
    {
        using var fixture = new SelfTestFixture();
        var recorded = ContractFixture.CreateIdentity(ownerAdmissionIdentity: fixture.Admission.AdmissionIdentity,
            sha256: new string('b', 64));
        fixture.LauncherStore.Initial = new(LauncherBootstrapState.Create(fixture.Root, recorded, recorded, null, null),
            LauncherBootstrapStateLoadIssue.None);

        await AssertQueryFailureAsync(fixture, LauncherInstallationSelfTestIssue.ActiveLauncherMismatch);
    }

    /// <summary>A terminal authority change discards both observations and reports StateChanged.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TerminalSnapshotChangePublishesNoPartialFacts(bool launcherChanged)
    {
        using var fixture = new SelfTestFixture();
        if (launcherChanged)
        {
            fixture.LauncherStore.Terminal = new(LauncherBootstrapState.Create(fixture.Root, fixture.Identity,
                fixture.Identity, null, fixture.Identity), LauncherBootstrapStateLoadIssue.None);
        }
        else
        {
            fixture.AppReader.Terminal = new(VersionManagerState.Create(null, fixture.Identity.OwnerAppVersion,
                fixture.Identity.OwnerAppVersion, [fixture.Admission], null, null, true,
                managedRootIdentity: fixture.Root), VersionManagerStateLoadIssue.None);
        }
        await AssertQueryFailureAsync(fixture, LauncherInstallationSelfTestIssue.StateChanged);
        Assert.Equal(0, fixture.LauncherStore.Writes);
    }

    /// <summary>The source's application read categories map in order before any launcher observation.</summary>
    [Theory]
    [InlineData(VersionManagerStateLoadIssue.Missing, LauncherInstallationSelfTestIssue.AppStateMissing)]
    [InlineData(VersionManagerStateLoadIssue.Invalid, LauncherInstallationSelfTestIssue.AppStateInvalid)]
    [InlineData(VersionManagerStateLoadIssue.Unavailable, LauncherInstallationSelfTestIssue.AppStateUnavailable)]
    [InlineData(VersionManagerStateLoadIssue.ManagedRootMismatch, LauncherInstallationSelfTestIssue.ManagedRootMismatch)]
    public async Task AppReadFailurePrecedesLauncherRead(VersionManagerStateLoadIssue input, LauncherInstallationSelfTestIssue expected)
    {
        using var fixture = new SelfTestFixture();
        fixture.AppReader.Initial = new(null, input);
        await AssertQueryFailureAsync(fixture, expected);
        Assert.Equal(0, fixture.LauncherStore.Reads);
    }

    /// <summary>A launcher-state read failure stops before Bootstrap observation or terminal reads.</summary>
    /// <param name="input">The launcher-state read failure.</param>
    /// <param name="expected">The corresponding self-test issue.</param>
    [Theory]
    [InlineData(LauncherBootstrapStateLoadIssue.Missing, LauncherInstallationSelfTestIssue.LauncherStateMissing)]
    [InlineData(LauncherBootstrapStateLoadIssue.Invalid, LauncherInstallationSelfTestIssue.LauncherStateInvalid)]
    [InlineData(LauncherBootstrapStateLoadIssue.Unavailable, LauncherInstallationSelfTestIssue.LauncherStateUnavailable)]
    public async Task LauncherReadFailurePrecedesBootstrapObservation(
        LauncherBootstrapStateLoadIssue input, LauncherInstallationSelfTestIssue expected)
    {
        using var fixture = new SelfTestFixture();
        fixture.LauncherStore.Initial = new(null, input);
        File.Delete(fixture.BootstrapPath);
        await AssertQueryFailureAsync(fixture, expected);
        Assert.Equal(1, fixture.AppReader.Reads);
        Assert.Equal(1, fixture.LauncherStore.Reads);
        Assert.Equal(0, fixture.LauncherStore.Writes);
    }

    /// <summary>An unreadable terminal app snapshot stops before the terminal launcher read.</summary>
    /// <param name="launcherUnreadable">Whether the launcher rather than the app becomes unreadable.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TerminalReadFailurePublishesNoPartialFacts(bool launcherUnreadable)
    {
        using var fixture = new SelfTestFixture();
        if (launcherUnreadable)
        {
            fixture.LauncherStore.Terminal = new(null, LauncherBootstrapStateLoadIssue.Unavailable);
        }
        else
        {
            fixture.AppReader.Terminal = new(null, VersionManagerStateLoadIssue.Unavailable);
        }
        await AssertQueryFailureAsync(fixture, LauncherInstallationSelfTestIssue.StateChanged);
        Assert.Equal(2, fixture.AppReader.Reads);
        Assert.Equal(launcherUnreadable ? 2 : 1, fixture.LauncherStore.Reads);
        Assert.Equal(0, fixture.LauncherStore.Writes);
    }

    /// <summary>The fixed executable ceiling rejects zero, negative and one byte above the frozen maximum.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(200000001)]
    public void SelfTestRejectsInvalidBootstrapLimit(int maximumBytes)
    {
        using var fixture = new SelfTestFixture();
        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.Query(maximumBytes));
    }

    /// <summary>Bootstrap observation admits the exact frozen 200,000,000-byte ceiling and one byte below it.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public async Task BootstrapObservationPreservesFrozenBoundary(int delta)
    {
        using var fixture = new SelfTestFixture();
        using (var output = new FileStream(fixture.BootstrapPath, FileMode.Open, FileAccess.Write, FileShare.None))
        {
            output.SetLength(200_000_000L + delta);
        }
        var result = await fixture.Query(200_000_000).QueryAsync(TestContext.Current.CancellationToken);
        Assert.Equal(delta <= 0, result.IsHealthy);
        Assert.Equal(delta <= 0 ? LauncherInstallationSelfTestIssue.None : LauncherInstallationSelfTestIssue.BootstrapInvalid,
            result.Issue);
        if (delta <= 0)
        {
            Assert.Equal(200_000_000L + delta, result.Bootstrap!.Size);
        }
        else
        {
            Assert.Null(result.Bootstrap);
            Assert.Null(result.ActiveLauncher);
        }
    }

    private static async Task AssertQueryFailureAsync(SelfTestFixture fixture, LauncherInstallationSelfTestIssue expected)
    {
        var result = await fixture.Query().QueryAsync(TestContext.Current.CancellationToken);
        Assert.Equal(expected, result.Issue);
        Assert.Null(result.Bootstrap);
        Assert.Null(result.ActiveLauncher);
    }
}

internal sealed class SelfTestFixture : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    internal SelfTestFixture()
    {
        Root = Directory.CreateDirectory(_workspace.PathFor("managed")).FullName;
        Admission = ContractFixture.Admission(ContractFixture.App100, "self-test-admission", 'c');
        Identity = ContractFixture.CreateIdentity(owner: Admission.Version, ownerAdmissionIdentity: Admission.AdmissionIdentity,
            ownerReleaseManifestSha256: Admission.ReleaseManifestSha256);
        AppReader = new()
        {
            Initial = new(VersionManagerState.Create(null, Admission.Version, Admission.Version,
            [Admission], null, null, false, managedRootIdentity: Root), VersionManagerStateLoadIssue.None)
        };
        LauncherStore = new()
        {
            Initial = new(LauncherBootstrapState.Create(Root, Identity, Identity, null, null),
            LauncherBootstrapStateLoadIssue.None)
        };
        BootstrapPath = _workspace.Write("managed/" + ContractFixture.BootstrapFileName, [1, 2, 3]);
    }

    internal string Root { get; }
    internal string BootstrapPath { get; }
    internal ManagedVersionAdmission Admission { get; }
    internal ManagedLauncherIdentity Identity { get; }
    internal SelfTestAppReader AppReader { get; }
    internal SelfTestLauncherStore LauncherStore { get; }

    internal VersionManagerState WithUpdateInstalled(ManagedAppVersion active) =>
        VersionManagerState.Create(null, active, active, [Admission, ActivationFixture.Admission(ContractFixture.App101)],
            null, null, false, managedRootIdentity: Root);

    internal FileSystemLauncherInstallationSelfTest Query(int maximumBytes = 200_000_000) =>
        new(ContractFixture.Descriptor, maximumBytes, Root, AppReader, LauncherStore, new SelfTestLauncherRepository(Identity));
    public void Dispose() => _workspace.Dispose();
}

internal sealed class SelfTestAppReader : IVersionManagerStateReader
{
    internal VersionManagerStateLoadResult Initial { get; set; } = null!;
    internal VersionManagerStateLoadResult? Terminal { get; set; }
    internal int Reads { get; private set; }
    public ValueTask<VersionManagerStateLoadResult> LoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(++Reads == 1 ? Initial : Terminal ?? Initial);
    }
}

internal sealed class SelfTestLauncherStore : ILauncherBootstrapStateStore
{
    internal LauncherBootstrapStateLoadResult Initial { get; set; } = null!;
    internal LauncherBootstrapStateLoadResult? Terminal { get; set; }
    internal int Reads { get; private set; }
    internal int Writes { get; private set; }
    public ValueTask<LauncherBootstrapStateLoadResult> LoadAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(++Reads == 1 ? Initial : Terminal ?? Initial);
    }
    public ValueTask<LauncherBootstrapStateSaveResult> TrySaveAsync(LauncherBootstrapState state, CancellationToken cancellationToken)
    {
        Writes++;
        throw new InvalidOperationException("Read-only self-test must not write.");
    }
}

internal sealed class SelfTestLauncherRepository(ManagedLauncherIdentity identity) : IInstalledLauncherRepository
{
    public ValueTask<InstalledLauncherResult> VerifyAsync(string managedRoot, ManagedVersionAdmission admission,
        CancellationToken cancellationToken) => ValueTask.FromResult(new InstalledLauncherResult(identity, InstalledLauncherIssue.None));
    public ValueTask<InstalledLauncherLaunchResult> AcquireLaunchLeaseAsync(string managedRoot, ManagedVersionAdmission admission,
        CancellationToken cancellationToken) => throw new InvalidOperationException("Read-only self-test must not acquire a launch lease.");
}
