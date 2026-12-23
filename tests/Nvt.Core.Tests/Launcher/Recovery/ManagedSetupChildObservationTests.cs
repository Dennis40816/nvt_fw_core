// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Security.AccessControl;
using System.Security.Principal;
using Nvt.Core.Files.Windows;
using Nvt.Core.Tests.Files.Windows;
using Xunit;
using Native = Nvt.Core.Files.Windows.WindowsStablePathCustody.NativeMethods;

namespace Nvt.Core.Tests.Launcher.Recovery;

/// <summary>Directly checks the two read-only staging-child observation contracts.</summary>
public sealed class ManagedSetupChildObservationTests
{
    /// <summary>Disposal is checked before even an invalid observation path is inspected.</summary>
    [Fact]
    public void DisposedObserversThrowBeforePathValidation()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        using var custody = Acquire(fixture);
        custody.Dispose();

        Assert.Throws<ObjectDisposedException>(() => custody.ObserveEmptyStagingChild(null!));
        Assert.Throws<ObjectDisposedException>(() => custody.ObserveOwnedStagingDeletion(null!, default));
    }

    /// <summary>Without a staging child neither observer evaluates the supplied path or calls its hook.</summary>
    [Fact]
    public void UninitializedObserversRejectWithoutOpening()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        using var custody = Acquire(fixture);

        AssertRejectedBeforeOpen(custody, "\0");
    }

    /// <summary>Both observers reject nested, sibling and outside entries before opening them.</summary>
    [Theory]
    [InlineData("nested")]
    [InlineData("sibling")]
    [InlineData("outside")]
    public void ObserversRejectNonDirectChildren(string location)
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        using var custody = Acquire(fixture);
        string child = CreateStaging(custody, fixture);
        string path = location switch
        {
            "nested" => Path.Combine(child, "nested", ".staging"),
            "sibling" => Path.Combine(fixture.StagingPath, "sibling"),
            _ => Path.Combine(fixture.Parent, "outside"),
        };
        Directory.CreateDirectory(path);

        AssertRejectedBeforeOpen(custody, path);
        Assert.True(Directory.Exists(path));
    }

    /// <summary>An empty child returns its identity; owned observation compares it and preserves it on absence.</summary>
    [Fact]
    public void ObserversKeepDistinctIdentityAndAbsenceResults()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        using var custody = Acquire(fixture);
        string path = Directory.CreateDirectory(Path.Combine(CreateStaging(custody, fixture), ".staging")).FullName;

        var initial = custody.ObserveEmptyStagingChild(path);
        Assert.Equal(WindowsSetupStagingCleanupState.Observed, initial.State);
        Assert.NotEqual(default, initial.Identity);
        var owned = custody.ObserveOwnedStagingDeletion(path, initial.Identity);
        Assert.Equal(new(WindowsSetupStagingCleanupState.OwnedDeletionPending, initial.Identity), owned);
        Assert.Equal(WindowsSetupStagingCleanupState.ChangedOrUnsafe,
            custody.ObserveOwnedStagingDeletion(path, default).State);

        Directory.Move(path, path + ".original");
        Directory.CreateDirectory(path);
        var replacement = custody.ObserveEmptyStagingChild(path);
        Assert.Equal(WindowsSetupStagingCleanupState.Observed, replacement.State);
        Assert.NotEqual(initial.Identity, replacement.Identity);
        Assert.Equal(WindowsSetupStagingCleanupState.ChangedOrUnsafe,
            custody.ObserveOwnedStagingDeletion(path, initial.Identity).State);
        Directory.Delete(path);
        Assert.Equal(new(WindowsSetupStagingCleanupState.Absent), custody.ObserveEmptyStagingChild(path));
        Assert.Equal(new(WindowsSetupStagingCleanupState.Absent, initial.Identity),
            custody.ObserveOwnedStagingDeletion(path, initial.Identity));
    }

    /// <summary>Content invalidates both observations even when the directory identity is still exact.</summary>
    [Fact]
    public void ObserversRejectNonemptyChildAndReleaseHandles()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        using var custody = Acquire(fixture);
        string path = Directory.CreateDirectory(Path.Combine(CreateStaging(custody, fixture), ".staging")).FullName;
        var initial = custody.ObserveEmptyStagingChild(path);
        Assert.Equal(WindowsSetupStagingCleanupState.Observed, initial.State);
        Directory.CreateDirectory(Path.Combine(path, "foreign"));

        AssertBothUnsafe(custody, path, initial.Identity);
        // An open that shares nothing fails while an observation handle with read access is still open.
        WindowsStablePathCustodyAcquisitionContractTests.OpenProbe(path, directory: true).Dispose();
    }

    /// <summary>A reparse child is rejected without following or changing its empty target.</summary>
    [Fact]
    public void ObserversRejectReparseChild()
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        using var custody = Acquire(fixture);
        string path = Path.Combine(CreateStaging(custody, fixture), ".staging");
        string target = Directory.CreateDirectory(Path.Combine(fixture.Parent, "target")).FullName;
        try
        {
            Directory.CreateSymbolicLink(path, target);
        }
        catch (UnauthorizedAccessException exception)
        {
            Assert.Skip($"Symbolic-link privilege is unavailable: {exception.Message}");
        }

        AssertBothUnsafe(custody, path, default);
        Directory.Delete(path);
        Assert.Empty(Directory.EnumerateFileSystemEntries(target));
    }

    /// <summary>Actual denied directory-read access maps to unsafe for both observation entry points.</summary>
    [Fact]
    public void ObserversRejectDeniedReadAccess()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows directory access rules are required.");
            return;
        }
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        using var custody = Acquire(fixture);
        string path = Directory.CreateDirectory(Path.Combine(CreateStaging(custody, fixture), ".staging")).FullName;
        var initial = custody.ObserveEmptyStagingChild(path);
        Assert.Equal(WindowsSetupStagingCleanupState.Observed, initial.State);
        var directory = new DirectoryInfo(path);
        DirectorySecurity security = directory.GetAccessControl();
        using var identity = WindowsIdentity.GetCurrent();
        var deny = new FileSystemAccessRule(identity.User!, FileSystemRights.ListDirectory, AccessControlType.Deny);
        security.AddAccessRule(deny);
        try
        {
            directory.SetAccessControl(security);
            AssertBothUnsafe(custody, path, initial.Identity);
        }
        finally
        {
            // Only modified sections are written back, so the restore edits the descriptor instead of reusing a copy.
            security.RemoveAccessRuleSpecific(deny);
            directory.SetAccessControl(security);
        }
        Assert.Equal(WindowsSetupStagingCleanupState.Observed, custody.ObserveEmptyStagingChild(path).State);
        Directory.Delete(path);
    }

    /// <summary>The owned status hook runs once after open, and pending status retains the expected identity.</summary>
    [Theory]
    [InlineData(Native.StatusDeletePending)]
    [InlineData(Native.StatusAccessDenied)]
    public void OwnedObserverKeepsStatusMapping(int status)
    {
        SetupFixture.RequireNative();
        using var fixture = new SetupFixture();
        using var custody = Acquire(fixture);
        string path = Directory.CreateDirectory(Path.Combine(CreateStaging(custody, fixture), ".staging")).FullName;
        var initial = custody.ObserveEmptyStagingChild(path);
        Assert.Equal(WindowsSetupStagingCleanupState.Observed, initial.State);
        int calls = 0;
        var result = custody.ObserveOwnedStagingDeletion(path, initial.Identity, actual =>
        {
            Assert.Equal(Native.StatusSuccess, actual);
            calls++;
            return status;
        });

        WindowsSetupStagingCleanupState expected = status == Native.StatusDeletePending
            ? WindowsSetupStagingCleanupState.OwnedDeletionPending
            : WindowsSetupStagingCleanupState.ChangedOrUnsafe;
        Assert.Equal(1, calls);
        Assert.Equal(expected, result.State);
        Assert.Equal(expected == WindowsSetupStagingCleanupState.OwnedDeletionPending ? initial.Identity : default,
            result.Identity);
        Directory.Delete(path);
    }

    private static WindowsSetupPathCustody Acquire(SetupFixture fixture)
    {
        WindowsStableCustodyIssue issue = WindowsSetupPathCustody.TryAcquire(fixture.Parent, out var custody);
        try
        {
            Assert.Equal(WindowsStableCustodyIssue.None, issue);
            var result = Assert.IsType<WindowsSetupPathCustody>(custody);
            custody = null;
            return result;
        }
        finally
        {
            custody?.Dispose();
        }
    }

    private static string CreateStaging(WindowsSetupPathCustody custody, SetupFixture fixture)
    {
        string child = Path.Combine(fixture.StagingPath, "child");
        Assert.Equal(Native.StatusSuccess, custody.CreateStaging(fixture.StagingPath, child));
        return child;
    }

    private static void AssertBothUnsafe(
        WindowsSetupPathCustody custody, string path, WindowsStablePathIdentity expectedIdentity)
    {
        Assert.Equal(new(WindowsSetupStagingCleanupState.ChangedOrUnsafe), custody.ObserveEmptyStagingChild(path));
        Assert.Equal(new(WindowsSetupStagingCleanupState.ChangedOrUnsafe),
            custody.ObserveOwnedStagingDeletion(path, expectedIdentity));
    }

    private static void AssertRejectedBeforeOpen(WindowsSetupPathCustody custody, string path)
    {
        AssertBothUnsafe(custody, path, default);
        Assert.Equal(WindowsSetupStagingCleanupState.ChangedOrUnsafe,
            custody.ObserveOwnedStagingDeletion(path, default, _ =>
                throw new InvalidOperationException("Invalid child must not reach the status hook.")).State);
    }
}
