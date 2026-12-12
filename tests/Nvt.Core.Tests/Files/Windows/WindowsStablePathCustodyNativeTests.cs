// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Microsoft.Win32.SafeHandles;
using Nvt.Core.Files.Windows;
using Xunit;
using static Nvt.Core.Files.Windows.WindowsStablePathCustody.NativeMethods;

namespace Nvt.Core.Tests.Files.Windows;

/// <summary>Checks the Windows metadata and relative file operations used by file stores.</summary>
public sealed class WindowsStablePathCustodyNativeTests
{
    /// <summary>Metadata opens require no content access and share with an exclusive writer.</summary>
    [Fact]
    public void IdentityRecognizesDifferentSpellingsAndDistinguishesEqualContent()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows file identity.");
        using var workspace = new TestWorkspace();
        string path = workspace.Write("input.bin", [1]);
        string other = workspace.Write("other.bin", [1]);
        string alias = workspace.CreateHardLink("alias.bin", "input.bin");
        using SafeFileHandle writer = File.OpenHandle(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        WindowsStablePathIdentity identity = ReadIdentity(path);

        Assert.Equal(identity, ReadIdentity(workspace.PathFor("./INPUT.bin")));
        Assert.Equal(identity, ReadIdentity(alias));
        WindowsStablePathIdentity different = ReadIdentity(other);
        Assert.Equal(identity.VolumeSerialNumber, different.VolumeSerialNumber);
        Assert.NotEqual((identity.FileIdLow, identity.FileIdHigh), (different.FileIdLow, different.FileIdHigh));
    }

    /// <summary>Opening a missing entry and querying its invalid handle preserve distinct Win32 errors.</summary>
    [Fact]
    public void IdentityPreservesNativeErrors()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows file identity.");
        using var workspace = new TestWorkspace();
        using SafeFileHandle missing = WindowsStablePathCustody.OpenIdentityHandle(
            workspace.PathFor("missing.bin"), out int error);

        Assert.True(missing.IsInvalid);
        Assert.Equal(ErrorFileNotFound, error);
        Assert.False(WindowsStablePathCustody.TryGetIdentity(missing, out _, out error));
        Assert.Equal(6, error); // ERROR_INVALID_HANDLE
    }

    /// <summary>A lease shares reads and writes, blocks deletion and disappears when its owner closes it.</summary>
    [Fact]
    public void RelativeLeasePreservesSharingAndDeletesOnClose()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows relative creation.");
        using var workspace = new TestWorkspace();
        string name = $".output.bin.{Guid.NewGuid():N}.lease";
        string path = workspace.PathFor(name);
        const uint fullShare = ShareRead | ShareWrite | ShareDelete;
        using WindowsStablePathCustody custody = Assert.IsType<WindowsStablePathCustody>(
            WindowsStablePathCustody.TryAcquireWritableParent(
                workspace.Root, cancellationToken: TestContext.Current.CancellationToken).Custody);
        SafeFileHandle parent = Assert.IsType<SafeFileHandle>(custody.RootDirectoryHandle);
        Assert.True(WindowsStablePathCustody.TryGetAttributes(parent, out FileAttributes attributes, out int error));
        Assert.Equal(0, error);
        Assert.True(attributes.HasFlag(FileAttributes.Directory));
        Assert.False(attributes.HasFlag(FileAttributes.ReparsePoint));

        int status = WindowsStablePathCustody.CreateRelative(parent, name, Delete | Synchronize,
            ShareRead | ShareWrite, OpenReparsePoint | DeleteOnClose | NonDirectoryFile | SynchronousIoNonAlert,
            FileCreate, out SafeFileHandle lease);
        using (lease)
        {
            Assert.Equal(StatusSuccess, status);
            Assert.False(lease.IsInvalid);
            using SafeFileHandle writer = File.OpenHandle(path, FileMode.Open, FileAccess.ReadWrite,
                FileShare.ReadWrite | FileShare.Delete);
            int conflict = WindowsStablePathCustody.CreateRelative(parent, name, Delete, fullShare,
                NonDirectoryFile, FileOpen, out SafeFileHandle denied);
            using (denied)
            {
                Assert.Equal(StatusSharingViolation, conflict);
            }
        }

        Assert.False(File.Exists(path));
        Assert.False(parent.IsClosed);
    }

    private static WindowsStablePathIdentity ReadIdentity(string path)
    {
        using SafeFileHandle handle = WindowsStablePathCustody.OpenIdentityHandle(path, out int error);
        Assert.Equal(0, error);
        Assert.True(WindowsStablePathCustody.TryGetIdentity(handle, out WindowsStablePathIdentity identity, out error));
        Assert.Equal(0, error);
        return identity;
    }
}
