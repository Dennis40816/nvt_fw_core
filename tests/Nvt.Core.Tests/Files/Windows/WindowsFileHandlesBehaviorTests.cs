// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Microsoft.Win32.SafeHandles;
using Nvt.Core.Files.Windows;
using Nvt.Core.TestSupport;
using Xunit;
using SharedTestWorkspace = Nvt.Core.TestSupport.TestWorkspace;
using static Nvt.Core.Files.Windows.WindowsStablePathCustody.NativeMethods;

namespace Nvt.Core.Tests.Files.Windows;

/// <summary>Checks native metadata errors and relative open/create behavior on ordinary files.</summary>
public sealed class WindowsFileHandlesBehaviorTests
{
    /// <summary>A missing ancestor reports path-not-found rather than a missing final filename.</summary>
    [Fact]
    public void OpenIdentityHandleReportsMissingParent()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows file handles are required.");
        using var workspace = SharedTestWorkspace.Create();
        string path = workspace.GetPath("missing/input.bin");

        using SafeFileHandle handle = WindowsFileHandles.OpenIdentityHandle(path, out int error);

        Assert.True(handle.IsInvalid);
        Assert.Equal(3, error); // ERROR_PATH_NOT_FOUND
    }

    /// <summary>Attributes can be read from an ordinary file without content access.</summary>
    [Fact]
    public void TryGetAttributesIdentifiesRegularFile()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows file handles are required.");
        using var workspace = SharedTestWorkspace.Create();
        string path = workspace.GetPath("input.bin");
        TestFiles.WriteAllBytes(path, [1]);
        using SafeFileHandle handle = WindowsFileHandles.OpenIdentityHandle(path, out _);

        bool success = WindowsFileHandles.TryGetAttributes(handle, out FileAttributes attributes, out int error);

        Assert.True(success);
        Assert.Equal(0, error);
        Assert.Equal((FileAttributes)0, attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint));
    }

    /// <summary>A failed metadata open retains the invalid-handle error when attributes are queried.</summary>
    [Fact]
    public void TryGetAttributesReportsInvalidHandle()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows file handles are required.");
        using var workspace = SharedTestWorkspace.Create();
        using SafeFileHandle handle = WindowsFileHandles.OpenIdentityHandle(workspace.GetPath("missing.bin"), out _);

        bool success = WindowsFileHandles.TryGetAttributes(handle, out _, out int error);

        Assert.False(success);
        Assert.Equal(6, error); // ERROR_INVALID_HANDLE
    }

    /// <summary>Create-only admission refuses an existing file and preserves its content.</summary>
    [Fact]
    public void CreateRelativeRejectsExistingFileWithoutChangingContent()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows relative creation is required.");
        using var workspace = SharedTestWorkspace.Create();
        string path = workspace.GetPath("existing.bin");
        TestFiles.WriteAllBytes(path, [1, 2, 3]);
        using SafeFileHandle parent = WindowsFileHandles.OpenIdentityHandle(workspace.RootPath, out _);

        int status = WindowsFileHandles.CreateRelative(parent, "existing.bin", GenericRead | Synchronize,
            ShareRead | ShareWrite | ShareDelete, NonDirectoryFile | SynchronousIoNonAlert,
            FileCreate, out SafeFileHandle child);

        using (child)
        {
            Assert.Equal(unchecked((int)0xC0000035), status); // STATUS_OBJECT_NAME_COLLISION
            Assert.True(child.IsInvalid);
        }
        Assert.Equal([1, 2, 3], TestFiles.ReadAllBytes(path));
    }

    /// <summary>Open-only admission does not create a missing file.</summary>
    [Fact]
    public void CreateRelativeOpenRejectsMissingFileWithoutCreatingIt()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows relative creation is required.");
        using var workspace = SharedTestWorkspace.Create();
        string path = workspace.GetPath("missing.bin");
        using SafeFileHandle parent = WindowsFileHandles.OpenIdentityHandle(workspace.RootPath, out _);

        int status = WindowsFileHandles.CreateRelative(parent, "missing.bin", GenericRead | Synchronize,
            ShareRead | ShareWrite | ShareDelete, NonDirectoryFile | SynchronousIoNonAlert,
            FileOpen, out SafeFileHandle child);

        using (child)
        {
            Assert.Equal(unchecked((int)0xC0000034), status); // STATUS_OBJECT_NAME_NOT_FOUND
            Assert.True(child.IsInvalid);
        }
        Assert.False(File.Exists(path));
    }

    /// <summary>A relative open returns readable existing content through the supplied directory.</summary>
    [Fact]
    public void CreateRelativeOpensExistingContent()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows relative creation is required.");
        using var workspace = SharedTestWorkspace.Create();
        TestFiles.WriteAllBytes(workspace.GetPath("input.bin"), [42]);
        using SafeFileHandle parent = WindowsFileHandles.OpenIdentityHandle(workspace.RootPath, out _);

        int status = WindowsFileHandles.CreateRelative(parent, "input.bin", GenericRead | Synchronize,
            ShareRead | ShareWrite | ShareDelete, NonDirectoryFile | SynchronousIoNonAlert,
            FileOpen, out SafeFileHandle child);

        using (child)
        {
            Assert.Equal(0, status);
            using var stream = new FileStream(child, FileAccess.Read);
            Assert.Equal(42, stream.ReadByte());
            Assert.Equal(-1, stream.ReadByte());
        }
    }
}
