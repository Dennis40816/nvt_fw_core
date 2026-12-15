// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Microsoft.Win32.SafeHandles;
using Nvt.Core.Files.Windows;
using Nvt.Core.Launcher.Setup;
using Nvt.Core.Tests.Files.Windows;
using Nvt.Core.Tests.Launcher.Repository;
using Xunit;
using Native = Nvt.Core.Files.Windows.WindowsStablePathCustody.NativeMethods;
using TestSymbolicLinks = Nvt.Core.Tests.Files.TestSymbolicLinks;

namespace Nvt.Core.Tests.Launcher.Recovery;

public sealed partial class ManagedSetupStagingCleanupRetryTests
{
    /// <summary>Unexpected staging content prevents every delete attempt and remains recovery evidence.</summary>
    [Fact]
    public async Task NonemptyRepositoryStagingFailsBeforeAnyDeleteAttempt()
    {
        SetupFixture.RequireNative();
        using var repository = new RepositoryFixture();
        using var fixture = new SetupFixture(installedPackage: repository.Package);
        string? sentinel = null;
        int attempts = 0;
        var result = await fixture.MaterializeAsync(repository, new()
        {
            BeforeRepositoryStagingCleanup = path =>
            {
                sentinel = Path.Combine(path, "unexpected.bin");
                SetupFixture.Write(sentinel, "keep");
            },
            RepositoryStagingCleanupAttemptObserved = (_, _) => attempts++,
        });
        using var installation = result.Installation;

        Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired, result.Issue);
        Assert.Null(installation);
        Assert.Equal(0, attempts);
        Assert.NotNull(sentinel);
        Assert.True(File.Exists(sentinel));
        Assert.Equal("keep", await SetupFixture.TextAsync(sentinel));
        Assert.False(Directory.Exists(fixture.Root));
        Assert.True(File.Exists(fixture.MarkerPath));
        Assert.Equal("staging", fixture.Codec.Decode(await SetupFixture.ReadAsync(fixture.MarkerPath))!.Phase);
    }

    /// <summary>A file substituted for staging is preserved without a cleanup attempt.</summary>
    [Fact]
    public async Task RepositoryStagingFileSubstitutionFailsBeforeAnyDeleteAttempt()
    {
        SetupFixture.RequireNative();
        using var repository = new RepositoryFixture();
        using var fixture = new SetupFixture(installedPackage: repository.Package);
        string? substitutedPath = null;
        int attempts = 0;
        var result = await fixture.MaterializeAsync(repository, new()
        {
            BeforeRepositoryStagingCleanup = path =>
            {
                Directory.Delete(path);
                SetupFixture.Write(path, "replacement");
                substitutedPath = path;
            },
            RepositoryStagingCleanupAttemptObserved = (_, _) => attempts++,
        });
        using var installation = result.Installation;

        Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired, result.Issue);
        Assert.Null(installation);
        Assert.Equal(0, attempts);
        Assert.NotNull(substitutedPath);
        Assert.True(File.Exists(substitutedPath));
        Assert.Equal("replacement", await SetupFixture.TextAsync(substitutedPath));
        Assert.False(Directory.Exists(fixture.Root));
        Assert.True(File.Exists(fixture.MarkerPath));
        Assert.Equal("staging", fixture.Codec.Decode(await SetupFixture.ReadAsync(fixture.MarkerPath))!.Phase);
    }

    /// <summary>A reparse substitution is rejected without touching its target or starting deletion.</summary>
    [Fact]
    public async Task RepositoryStagingReparseSubstitutionFailsBeforeAnyDeleteAttempt()
    {
        SetupFixture.RequireNative();
        using var repository = new RepositoryFixture();
        using var fixture = new SetupFixture(installedPackage: repository.Package);
        string outside = Directory.CreateDirectory(Path.Combine(fixture.Parent, "outside")).FullName;
        string outsideSentinel = Path.Combine(outside, "keep.txt");
        SetupFixture.Write(outsideSentinel, "keep");
        string? link = null;
        int attempts = 0;
        var result = await fixture.MaterializeAsync(repository, new()
        {
            BeforeRepositoryStagingCleanup = path =>
            {
                Directory.Delete(path);
                TestSymbolicLinks.CreateDirectoryOrSkip(path, outside);
                link = path;
            },
            RepositoryStagingCleanupAttemptObserved = (_, _) => attempts++,
        });
        using var installation = result.Installation;

        Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired, result.Issue);
        Assert.Null(installation);
        Assert.Equal(0, attempts);
        Assert.NotNull(link);
        Assert.True(Directory.Exists(link));
        Assert.True(File.Exists(outsideSentinel));
        Assert.Equal("keep", await SetupFixture.TextAsync(outsideSentinel));
        Assert.False(Directory.Exists(fixture.Root));
        Assert.True(File.Exists(fixture.MarkerPath));
        Assert.Equal("staging", fixture.Codec.Decode(await SetupFixture.ReadAsync(fixture.MarkerPath))!.Phase);
    }

    /// <summary>Cancellation during the cleanup delay preserves the unpromoted root's recovery marker.</summary>
    [Fact]
    public async Task RepositoryStagingCleanupCancellationPreservesRecoveryEvidence()
    {
        SetupFixture.RequireNative();
        using var repository = new RepositoryFixture();
        using var fixture = new SetupFixture(installedPackage: repository.Package);
        using var cancellation = new CancellationTokenSource();
        SafeFileHandle? held = null;
        int attempts = 0;
        var delays = new List<TimeSpan>();
        try
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await fixture.MaterializeAsync(repository, new()
                {
                    BeforeRepositoryStagingCleanup = path => held = WindowsStablePathCustodyAcquisitionContractTests
                        .OpenProbe(path, directory: true, shareMode: Native.ShareRead | Native.ShareWrite),
                    RepositoryStagingCleanupAttemptObserved = (attempt, _) => attempts = attempt,
                    RepositoryStagingCleanupDelay = (delay, token) =>
                    {
                        delays.Add(delay);
                        return CancelThenThrowAsync(cancellation, token);
                    },
                }, cancellation.Token));
        }
        finally
        {
            held?.Dispose();
        }

        Assert.Equal(1, attempts);
        Assert.Equal(TimeSpan.FromMilliseconds(250), Assert.Single(delays));
        Assert.False(Directory.Exists(fixture.Root));
        Assert.True(File.Exists(fixture.MarkerPath));
        Assert.Equal("staging", fixture.Codec.Decode(await SetupFixture.ReadAsync(fixture.MarkerPath))!.Phase);
    }

    /// <summary>A staging child already marked for deletion cannot become an owned cleanup attempt.</summary>
    [Fact]
    public async Task PreexistingRepositoryStagingDeletePendingIsTerminal()
    {
        SetupFixture.RequireNative();
        using var repository = new RepositoryFixture();
        using var fixture = new SetupFixture(installedPackage: repository.Package);
        SafeFileHandle? held = null;
        int attempts = 0;
        ManagedFirstInstallationMaterializationResult result;
        try
        {
            result = await fixture.MaterializeAsync(repository, new()
            {
                BeforeRepositoryStagingCleanup = path =>
                {
                    held = Native.CreateFile(path, Native.ReadAttributes | Native.Synchronize | Native.Delete,
                        Native.ShareRead | Native.ShareWrite | Native.ShareDelete, 0, Native.OpenExisting,
                        Native.BackupSemantics | Native.OpenReparsePoint | Native.DeleteOnClose, 0);
                    Assert.False(held.IsInvalid);
                    Assert.True(WindowsStablePathCustody.MarkDeleteOnClose(held));
                },
                RepositoryStagingCleanupAttemptObserved = (_, _) => attempts++,
            });
        }
        finally
        {
            held?.Dispose();
        }
        using var installation = result.Installation;

        Assert.Equal(ManagedFirstInstallationMaterializationIssue.RecoveryRequired, result.Issue);
        Assert.Null(installation);
        Assert.Equal(0, attempts);
        Assert.False(Directory.Exists(fixture.Root));
        Assert.True(File.Exists(fixture.MarkerPath));
        Assert.Equal("staging", fixture.Codec.Decode(await SetupFixture.ReadAsync(fixture.MarkerPath))!.Phase);
    }

    private static async ValueTask CancelThenThrowAsync(CancellationTokenSource source, CancellationToken token)
    {
        await source.CancelAsync();
        token.ThrowIfCancellationRequested();
    }
}
