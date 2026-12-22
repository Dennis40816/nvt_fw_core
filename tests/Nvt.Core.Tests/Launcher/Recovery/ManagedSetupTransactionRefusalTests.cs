// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.Versioning;
using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Setup;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Recovery;

/// <summary>Checks promoted transaction refusals and retention of recovery evidence.</summary>
public sealed class ManagedSetupTransactionRefusalTests
{
    /// <summary>Recording launch twice cannot rewrite the recorded recovery phase.</summary>
    [Fact]
    public async Task RepeatedLaunchRecordRetainsRecordedMarker()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        var result = await fixture.MaterializeAsync();
        Assert.True(result.IsSuccess, result.Issue.ToString());
        using var installation = result.Installation!;
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None,
            await installation.RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken));

        var repeated = await installation.RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedFirstInstallationTransactionIssue.RecoveryRequired, repeated);
        installation.Dispose();
        Assert.Equal("bootstrap-launch-recorded", await PhaseAsync(fixture));
    }

    /// <summary>Completion before the launch record preserves the promoted transaction.</summary>
    [Fact]
    public async Task CompletionBeforeLaunchRecordRetainsPromotedMarker()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        var result = await fixture.MaterializeAsync();
        Assert.True(result.IsSuccess, result.Issue.ToString());
        using var installation = result.Installation!;

        var completed = await installation.CompleteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedFirstInstallationTransactionIssue.RecoveryRequired, completed);
        installation.Dispose();
        Assert.Equal("root-promoted", await PhaseAsync(fixture));
        Assert.True(Directory.Exists(fixture.Root));
    }

    /// <summary>An extra file present before recording prevents adoption of the changed tree.</summary>
    [Fact]
    public async Task LaunchRecordRefusesChangedRootWithoutDeletingFiles()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        var result = await fixture.MaterializeAsync();
        Assert.True(result.IsSuccess, result.Issue.ToString());
        using var installation = result.Installation!;
        string added = Path.Combine(fixture.Root, "diagnostic.txt");
        SetupFixture.Write(added, "host diagnostic");
        var recorded = await installation.RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedFirstInstallationTransactionIssue.RecoveryRequired, recorded);
        installation.Dispose();
        Assert.Equal("root-promoted", await PhaseAsync(fixture));
        Assert.Equal("host diagnostic", await SetupFixture.TextAsync(Path.Combine(fixture.Root, "diagnostic.txt")));
    }

    /// <summary>A changed tree cannot yield executable custody for Bootstrap launch.</summary>
    [Fact]
    public async Task BootstrapLeaseRefusesChangedRootWithoutDeletingFiles()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        var result = await fixture.MaterializeAsync();
        Assert.True(result.IsSuccess, result.Issue.ToString());
        using var installation = result.Installation!;
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None,
            await installation.RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken));
        SetupFixture.Write(Path.Combine(fixture.Root, "diagnostic.txt"), "host diagnostic");

        var acquired = await installation.AcquireBootstrapLaunchLeaseAsync(
            SetupFixture.PayloadIdentity().Bootstrap, TestContext.Current.CancellationToken);
        using var lease = acquired.Lease;

        Assert.Equal(ManagedExecutableLaunchIssue.UnsafePath, acquired.Issue);
        Assert.Null(lease);
        installation.Dispose();
        Assert.Equal("bootstrap-launch-recorded", await PhaseAsync(fixture));
        Assert.Equal("host diagnostic", await SetupFixture.TextAsync(Path.Combine(fixture.Root, "diagnostic.txt")));
    }

    /// <summary>An extra file between record and completion leaves all recovery evidence intact.</summary>
    [Fact]
    public async Task CompletionRefusesChangedRootWithoutDeletingFiles()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        var result = await fixture.MaterializeAsync();
        Assert.True(result.IsSuccess, result.Issue.ToString());
        using var installation = result.Installation!;
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None,
            await installation.RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken));
        SetupFixture.Write(Path.Combine(fixture.Root, "diagnostic.txt"), "host diagnostic");

        var completed = await installation.CompleteAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ManagedFirstInstallationTransactionIssue.RecoveryRequired, completed);
        installation.Dispose();
        Assert.Equal("bootstrap-launch-recorded", await PhaseAsync(fixture));
        Assert.Equal("host diagnostic", await SetupFixture.TextAsync(Path.Combine(fixture.Root, "diagnostic.txt")));
    }

    /// <summary>A byte-range lock on the marker prevents recording without losing the old phase.</summary>
    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task LaunchRecordRefusesLockedMarkerAndRetainsPhase()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        var result = await fixture.MaterializeAsync();
        Assert.True(result.IsSuccess, result.Issue.ToString());
        using var installation = result.Installation!;
        ManagedFirstInstallationTransactionIssue recorded;

        using (var contention = new FileStream(fixture.MarkerPath, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete))
        {
            contention.Lock(0, contention.Length);

            recorded = await installation.RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(ManagedFirstInstallationTransactionIssue.RecoveryRequired, recorded);
        installation.Dispose();
        Assert.Equal("root-promoted", await PhaseAsync(fixture));
    }

    /// <summary>Completion cannot delete a marker that is locked by another handle.</summary>
    [Fact]
    [SupportedOSPlatform("windows")]
    public async Task CompletionRefusesLockedMarkerAndRetainsPhase()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        var result = await fixture.MaterializeAsync();
        Assert.True(result.IsSuccess, result.Issue.ToString());
        using var installation = result.Installation!;
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None,
            await installation.RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken));
        ManagedFirstInstallationTransactionIssue completed;

        using (var contention = new FileStream(fixture.MarkerPath, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete))
        {
            contention.Lock(0, contention.Length);

            completed = await installation.CompleteAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(ManagedFirstInstallationTransactionIssue.RecoveryRequired, completed);
        installation.Dispose();
        Assert.Equal("bootstrap-launch-recorded", await PhaseAsync(fixture));
        Assert.True(Directory.Exists(fixture.Root));
    }

    /// <summary>Cancellation of recording propagates while preserving the promoted marker.</summary>
    [Fact]
    public async Task CancelledLaunchRecordPropagatesWithoutChangingMarker()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        var result = await fixture.MaterializeAsync();
        Assert.True(result.IsSuccess, result.Issue.ToString());
        using var installation = result.Installation!;
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await installation.RecordBootstrapLaunchAsync(cancellation.Token));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        installation.Dispose();
        Assert.Equal("root-promoted", await PhaseAsync(fixture));
    }

    /// <summary>Cancellation of completion propagates and cannot delete the recovery marker.</summary>
    [Fact]
    public async Task CancelledCompletionPropagatesWithoutDeletingMarker()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        var result = await fixture.MaterializeAsync();
        Assert.True(result.IsSuccess, result.Issue.ToString());
        using var installation = result.Installation!;
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None,
            await installation.RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken));
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            async () => await installation.CompleteAsync(cancellation.Token));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        installation.Dispose();
        Assert.Equal("bootstrap-launch-recorded", await PhaseAsync(fixture));
        Assert.True(Directory.Exists(fixture.Root));
    }

    // The installation holds the marker open, so a test reads the phase only after it disposed the installation.
    private static async Task<string> PhaseAsync(SetupFixture fixture) =>
        fixture.Codec.Decode(await SetupFixture.ReadAsync(fixture.MarkerPath))!.Phase;
}
