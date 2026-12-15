// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Microsoft.Win32.SafeHandles;
using Nvt.Core.Files.Windows;
using Nvt.Core.Launcher.Setup;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Files.Windows;
using Nvt.Core.Tests.Launcher.Repository;
using Xunit;
using Native = Nvt.Core.Files.Windows.WindowsStablePathCustody.NativeMethods;

namespace Nvt.Core.Tests.Launcher.Recovery;

/// <summary>Preserves repository staging retry, recovery evidence and promotion custody contracts.</summary>
public sealed partial class ManagedSetupStagingCleanupRetryTests
{
    /// <summary>A real package completes after one owned pending deletion without deleting twice.</summary>
    [Fact]
    public async Task RealPackageFirstInstallRetriesOneTransientRepositoryStagingCleanupAndCompletes()
    {
        SetupFixture.RequireNative();
        using var repository = new RepositoryFixture();
        using var fixture = new SetupFixture(installedPackage: repository.Package);
        SafeFileHandle? held = null;
        int deleteCalls = 0;
        var states = new List<WindowsSetupStagingCleanupState>();
        var delays = new List<TimeSpan>();
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        ManagedFirstInstallationMaterializationResult result;
        try
        {
            result = await fixture.MaterializeAsync(repository, new()
            {
                BeforeRepositoryStagingDelete = _ => deleteCalls++,
                // Share Delete so cleanup can mark deletion while this holder keeps it pending.
                BeforeRepositoryStagingCleanup = path => held = WindowsStablePathCustodyAcquisitionContractTests
                    .OpenProbe(path, directory: true, shareMode: Native.ShareRead | Native.ShareWrite | Native.ShareDelete),
                RepositoryStagingCleanupAttemptObserved = (_, state) => states.Add(state),
                RepositoryStagingCleanupDelay = (delay, token) =>
                {
                    token.ThrowIfCancellationRequested();
                    delays.Add(delay);
                    clock.Advance(delay);
                    held!.Dispose();
                    return ValueTask.CompletedTask;
                },
            });
        }
        finally
        {
            held?.Dispose();
        }
        using var installation = result.Installation!;

        Assert.True(result.IsSuccess, result.Issue.ToString());
        Assert.NotNull(held);
        Assert.Equal(1, deleteCalls);
        Assert.Collection(states,
            state => Assert.Equal(WindowsSetupStagingCleanupState.OwnedDeletionPending, state),
            state => Assert.Equal(WindowsSetupStagingCleanupState.Absent, state));
        Assert.Equal(TimeSpan.FromMilliseconds(250), Assert.Single(delays));
        Assert.Equal(DateTimeOffset.UnixEpoch.AddMilliseconds(250), clock.GetUtcNow());
        Assert.True(Directory.Exists(fixture.Root));
        Assert.False(Directory.Exists(Path.Combine(fixture.Root, ".staging")));
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None,
            await installation.RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken));
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None,
            await installation.CompleteAsync(TestContext.Current.CancellationToken));
        installation.Dispose();
        Assert.False(File.Exists(fixture.MarkerPath));
    }

    /// <summary>A real staging holder exhausts the exact pending-deletion budget without promotion.</summary>
    [Fact]
    public async Task PersistentRepositoryStagingHolderExhaustsExactBudgetWithoutPromotion()
    {
        SetupFixture.RequireNative();
        using var repository = new RepositoryFixture();
        using var fixture = new SetupFixture(installedPackage: repository.Package);
        SafeFileHandle? held = null;
        int deleteCalls = 0;
        var states = new List<WindowsSetupStagingCleanupState>();
        var delays = new List<TimeSpan>();
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        ManagedFirstInstallationMaterializationResult result;
        try
        {
            result = await fixture.MaterializeAsync(repository, new()
            {
                BeforeRepositoryStagingDelete = _ => deleteCalls++,
                BeforeRepositoryStagingCleanup = path => held = WindowsStablePathCustodyAcquisitionContractTests
                    .OpenProbe(path, directory: true, shareMode: Native.ShareRead | Native.ShareWrite | Native.ShareDelete),
                RepositoryStagingCleanupAttemptObserved = (_, state) => states.Add(state),
                RepositoryStagingCleanupDelay = (delay, token) =>
                {
                    token.ThrowIfCancellationRequested();
                    delays.Add(delay);
                    clock.Advance(delay);
                    return ValueTask.CompletedTask;
                },
            });
        }
        finally
        {
            held?.Dispose();
        }
        using var installation = result.Installation;

        Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired, result.Issue);
        Assert.Null(installation);
        Assert.NotNull(held);
        Assert.Equal(20, states.Count);
        Assert.All(states, state => Assert.Equal(WindowsSetupStagingCleanupState.OwnedDeletionPending, state));
        Assert.Equal(1, deleteCalls);
        Assert.Equal(19, delays.Count);
        Assert.All(delays, delay => Assert.Equal(TimeSpan.FromMilliseconds(250), delay));
        Assert.Equal(DateTimeOffset.UnixEpoch.AddMilliseconds(19 * 250), clock.GetUtcNow());
        Assert.False(Directory.Exists(fixture.Root));
        Assert.True(File.Exists(fixture.MarkerPath));
    }

    /// <summary>A replacement after owned deletion stays intact and blocks promotion.</summary>
    [Fact]
    public async Task RepositoryStagingReplacementAfterOwnedDeleteFailsAndSurvives()
    {
        SetupFixture.RequireNative();
        using var repository = new RepositoryFixture();
        using var fixture = new SetupFixture(installedPackage: repository.Package);
        SafeFileHandle? held = null;
        string? staging = null;
        string? sentinel = null;
        var states = new List<WindowsSetupStagingCleanupState>();
        ManagedFirstInstallationMaterializationResult result;
        try
        {
            result = await fixture.MaterializeAsync(repository, new()
            {
                BeforeRepositoryStagingCleanup = path =>
                {
                    staging = path;
                    held = WindowsStablePathCustodyAcquisitionContractTests.OpenProbe(path, directory: true,
                        shareMode: Native.ShareRead | Native.ShareWrite | Native.ShareDelete);
                },
                RepositoryStagingCleanupAttemptObserved = (_, state) => states.Add(state),
                RepositoryStagingCleanupDelay = (_, token) =>
                {
                    token.ThrowIfCancellationRequested();
                    Assert.Equal(WindowsSetupStagingCleanupState.OwnedDeletionPending, Assert.Single(states));
                    held!.Dispose();
                    Directory.CreateDirectory(staging!);
                    sentinel = Path.Combine(staging!, "replacement.txt");
                    SetupFixture.Write(sentinel, "replacement");
                    return ValueTask.CompletedTask;
                },
            });
        }
        finally
        {
            held?.Dispose();
        }
        using var installation = result.Installation;

        Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired, result.Issue);
        Assert.Null(installation);
        Assert.Collection(states,
            state => Assert.Equal(WindowsSetupStagingCleanupState.OwnedDeletionPending, state),
            state => Assert.Equal(WindowsSetupStagingCleanupState.ChangedOrUnsafe, state));
        Assert.NotNull(sentinel);
        Assert.True(File.Exists(sentinel));
        Assert.Equal("replacement", await SetupFixture.TextAsync(sentinel));
        Assert.False(Directory.Exists(fixture.Root));
        Assert.True(File.Exists(fixture.MarkerPath));
    }

    /// <summary>A transient native sharing status retries once and then completes the installation.</summary>
    [Fact]
    public async Task TransientRepositoryStagingSharingContentionRetriesAndCompletes()
    {
        SetupFixture.RequireNative();
        using var repository = new RepositoryFixture();
        using var fixture = new SetupFixture(installedPackage: repository.Package);
        int deleteOpens = 0;
        var states = new List<WindowsSetupStagingCleanupState>();
        var delays = new List<TimeSpan>();
        var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
        var result = await fixture.MaterializeAsync(repository, new()
        {
            RepositoryStagingCleanupAttemptObserved = (_, state) => states.Add(state),
            RepositoryStagingCleanupDelay = (delay, token) =>
            {
                token.ThrowIfCancellationRequested();
                delays.Add(delay);
                clock.Advance(delay);
                return ValueTask.CompletedTask;
            },
            RepositoryStagingDeleteOpenStatusOverride = actual =>
                ++deleteOpens == 1 ? Native.StatusSharingViolation : actual,
        });
        using var installation = result.Installation!;

        Assert.True(result.IsSuccess, result.Issue.ToString());
        Assert.Equal(2, deleteOpens);
        Assert.Collection(states,
            state => Assert.Equal(WindowsSetupStagingCleanupState.RetryableContention, state),
            state => Assert.Equal(WindowsSetupStagingCleanupState.Deleted, state));
        Assert.Equal(TimeSpan.FromMilliseconds(250), Assert.Single(delays));
        Assert.Equal(DateTimeOffset.UnixEpoch.AddMilliseconds(250), clock.GetUtcNow());
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None,
            await installation.RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken));
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None,
            await installation.CompleteAsync(TestContext.Current.CancellationToken));
        installation.Dispose();
        Assert.True(Directory.Exists(fixture.Root));
        Assert.False(File.Exists(fixture.MarkerPath));
    }

    /// <summary>Terminal delete-open statuses retain the marker without retrying or promoting.</summary>
    [Theory]
    [InlineData(Native.StatusAccessDenied)]
    [InlineData(Native.StatusObjectNameNotFound)]
    [InlineData(Native.StatusObjectPathNotFound)]
    [InlineData(Native.StatusDeletePending)]
    [InlineData(unchecked((int)0xC0000001))]
    public async Task TerminalRepositoryStagingNativeStatusFailsWithoutRetry(int nativeStatus)
    {
        SetupFixture.RequireNative();
        using var repository = new RepositoryFixture();
        using var fixture = new SetupFixture(installedPackage: repository.Package);
        var states = new List<WindowsSetupStagingCleanupState>();
        int delays = 0;
        var result = await fixture.MaterializeAsync(repository, new()
        {
            RepositoryStagingCleanupAttemptObserved = (_, state) => states.Add(state),
            RepositoryStagingCleanupDelay = (_, token) =>
            {
                token.ThrowIfCancellationRequested();
                delays++;
                return ValueTask.CompletedTask;
            },
            RepositoryStagingDeleteOpenStatusOverride = _ => nativeStatus,
        });
        using var installation = result.Installation;

        Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired, result.Issue);
        Assert.Null(installation);
        Assert.Equal(WindowsSetupStagingCleanupState.ChangedOrUnsafe, Assert.Single(states));
        Assert.Equal(0, delays);
        Assert.False(Directory.Exists(fixture.Root));
        Assert.True(File.Exists(fixture.MarkerPath));
        Assert.Equal("staging", fixture.Codec.Decode(await SetupFixture.ReadAsync(fixture.MarkerPath))!.Phase);
    }

    /// <summary>Native absence after our own deletion completes setup in one cleanup attempt.</summary>
    [Theory]
    [InlineData(Native.StatusObjectNameNotFound)]
    [InlineData(Native.StatusObjectPathNotFound)]
    public async Task OwnedRepositoryStagingNativeAbsenceCompletesInstallation(int nativeStatus)
    {
        SetupFixture.RequireNative();
        using var repository = new RepositoryFixture();
        using var fixture = new SetupFixture(installedPackage: repository.Package);
        var states = new List<WindowsSetupStagingCleanupState>();
        int delays = 0;
        var result = await fixture.MaterializeAsync(repository, new()
        {
            RepositoryStagingCleanupAttemptObserved = (_, state) => states.Add(state),
            RepositoryStagingCleanupDelay = (_, token) =>
            {
                token.ThrowIfCancellationRequested();
                delays++;
                return ValueTask.CompletedTask;
            },
            RepositoryOwnedDeletionObservationStatusOverride = _ => nativeStatus,
        });
        using var installation = result.Installation!;

        Assert.True(result.IsSuccess, result.Issue.ToString());
        Assert.Equal(WindowsSetupStagingCleanupState.Deleted, Assert.Single(states));
        Assert.Equal(0, delays);
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None,
            await installation.RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken));
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None,
            await installation.CompleteAsync(TestContext.Current.CancellationToken));
        installation.Dispose();
        Assert.True(Directory.Exists(fixture.Root));
        Assert.False(File.Exists(fixture.MarkerPath));
    }

    /// <summary>Promotion retains native custody before the closed tree is captured again.</summary>
    [Fact]
    public async Task WholeRootPromotionTransfersCustodyWithoutReplacementWindow()
    {
        SetupFixture.RequireNative();
        using var repository = new RepositoryFixture();
        using var fixture = new SetupFixture(installedPackage: repository.Package);
        bool replacementBlocked = false;
        var result = await fixture.MaterializeAsync(repository, new()
        {
            AfterRootPromotion = root =>
            {
                try
                {
                    Directory.Move(root, root + ".replacement");
                }
                catch (IOException)
                {
                    replacementBlocked = true;
                }
            },
        });
        using var installation = result.Installation!;

        Assert.True(result.IsSuccess, result.Issue.ToString());
        Assert.True(replacementBlocked);
        Assert.True(Directory.Exists(fixture.Root));
        Assert.False(Directory.Exists(fixture.Root + ".replacement"));
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None,
            await installation.RecordBootstrapLaunchAsync(TestContext.Current.CancellationToken));
        Assert.Equal(ManagedFirstInstallationTransactionIssue.None,
            await installation.CompleteAsync(TestContext.Current.CancellationToken));
        installation.Dispose();
        Assert.False(File.Exists(fixture.MarkerPath));
    }
}
