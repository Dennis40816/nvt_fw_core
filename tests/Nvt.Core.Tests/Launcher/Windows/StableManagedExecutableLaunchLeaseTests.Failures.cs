// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Contracts;
using Nvt.Core.Launcher.Windows;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Launcher.Contracts;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Windows;

public sealed partial class StableManagedExecutableLaunchLeaseTests
{
    /// <summary>A removed executable is unavailable rather than a content mismatch.</summary>
    [Fact]
    public async Task MissingExecutableReturnsUnavailable()
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        string executable = workspace.GetPath(ContractFixture.ApplicationPath);

        var result = await StableManagedExecutableLaunchLease.TryAcquireAsync(executable,
            68, ContractFixture.LauncherSha, 68, TestContext.Current.CancellationToken);
        using var lease = result.Lease;

        Assert.Null(lease);
        Assert.Equal(ManagedExecutableLaunchIssue.Unavailable, result.Issue);
    }

    /// <summary>A missing executable measurement publishes no partial identity.</summary>
    [Fact]
    public async Task MissingExecutableMeasurementReturnsUnavailable()
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        string executable = workspace.GetPath(ContractFixture.ApplicationPath);

        var result = await StableManagedExecutableLaunchLease.TryMeasureAsync(executable,
            68, TestContext.Current.CancellationToken);

        Assert.Equal(ManagedExecutableLaunchIssue.Unavailable, result.Issue);
        Assert.Equal(0, result.Length);
        Assert.Empty(result.Sha256);
        Assert.False(result.IsMeasured);
    }

    /// <summary>A stale expected length rejects verified-tree creation and releases transferred handles.</summary>
    [Theory]
    [InlineData(67)]
    [InlineData(69)]
    public async Task VerifiedTreeLengthMismatchReleasesCustody(long expectedLength)
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        byte[] bytes = PortableExecutable();
        string executable = workspace.GetPath(ContractFixture.ApplicationPath);
        TestFiles.WriteAllBytes(executable, bytes);

        var result = await StableManagedExecutableLaunchLease.TryCreateFromVerifiedTreeAsync(
            Acquire(workspace.RootPath), ContractFixture.ApplicationPath,
            expectedLength, Hash(bytes), 128, TestContext.Current.CancellationToken);
        using var lease = result.Lease;

        Assert.Null(lease);
        Assert.Equal(ManagedExecutableLaunchIssue.Tampered, result.Issue);
        string released = workspace.GetPath("released.exe");
        TestFiles.Move(executable, released);
        Assert.True(File.Exists(released));
    }

    /// <summary>Cancellation of one destination does not prevent copying the held executable again.</summary>
    [Fact]
    public async Task CopyCanBeRetriedAfterCancellation()
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        byte[] bytes = PortableExecutable();
        string executable = workspace.GetPath(ContractFixture.ApplicationPath);
        TestFiles.WriteAllBytes(executable, bytes);
        var acquired = await StableManagedExecutableLaunchLease.TryAcquireMeasuredAsync(executable,
            68, TestContext.Current.CancellationToken);
        using StableManagedExecutableLaunchLease lease = Assert.IsType<StableManagedExecutableLaunchLease>(acquired.Lease);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await lease.CopyToAsync(workspace.GetPath("cancelled.exe"), cancellation.Token));
        string destination = workspace.GetPath("retry.exe");

        await lease.CopyToAsync(destination, TestContext.Current.CancellationToken);

        Assert.Equal(bytes, TestFiles.ReadAllBytes(destination));
    }

    /// <summary>Measurement reports the exact length and digest of the synthetic executable.</summary>
    [Fact]
    public async Task MeasurementReportsExactExecutableIdentity()
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        string executable = workspace.GetPath(ContractFixture.ApplicationPath);
        TestFiles.WriteAllBytes(executable, PortableExecutable());

        var result = await StableManagedExecutableLaunchLease.TryMeasureAsync(executable,
            68, TestContext.Current.CancellationToken);

        Assert.True(result.IsMeasured);
        Assert.Equal(68, result.Length);
        Assert.Equal("0236d21cc1581cc69caee3e36558fa688e6b45591561175d1304aa00355afb79", result.Sha256);
    }

    /// <summary>A completed measurement leaves the executable available for exclusive access.</summary>
    [Fact]
    public async Task MeasurementReleasesExecutableBeforeReturning()
    {
        RequireWindows();
        using var workspace = TestWorkspace.Create();
        string executable = workspace.GetPath(ContractFixture.ApplicationPath);
        TestFiles.WriteAllBytes(executable, PortableExecutable());

        var result = await StableManagedExecutableLaunchLease.TryMeasureAsync(executable,
            68, TestContext.Current.CancellationToken);

        Assert.True(result.IsMeasured);
        using var exclusive = new FileStream(executable, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Equal(68, exclusive.Length);
    }
}
