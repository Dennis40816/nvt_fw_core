// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Nvt.Core.Files.Windows;
using Nvt.Core.TestSupport;
using Xunit;
using SharedTestWorkspace = Nvt.Core.TestSupport.TestWorkspace;

namespace Nvt.Core.Tests.Files.Windows;

public sealed partial class WindowsStablePathCustodyAcquisitionContractTests
{
    /// <summary>Case-distinct native names collide in the normalized inventory and release every captured handle.</summary>
    [Fact]
    public void CaptureNameCollisionReturnsChangedAndReleasesPartialTree()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string root = Directory.CreateDirectory(workspace.GetPath("case/tree")).FullName;
        using (SafeFileHandle directory = WindowsStablePathCustody.NativeMethods.CreateFile(root,
            WindowsStablePathCustody.NativeMethods.ReadAttributes | WindowsStablePathCustody.NativeMethods.WriteAttributes,
            WindowsStablePathCustody.NativeMethods.ShareRead | WindowsStablePathCustody.NativeMethods.ShareWrite |
                WindowsStablePathCustody.NativeMethods.ShareDelete,
            0, WindowsStablePathCustody.NativeMethods.OpenExisting,
            WindowsStablePathCustody.NativeMethods.BackupSemantics | WindowsStablePathCustody.NativeMethods.OpenReparsePoint, 0))
        {
            Assert.False(directory.IsInvalid);
            nint buffer = Marshal.AllocHGlobal(sizeof(uint));
            try
            {
                Marshal.WriteInt32(buffer, 1); // FILE_CS_FLAG_CASE_SENSITIVE_DIR.
                int status = WindowsStablePathCustody.NativeMethods.NtSetInformationFile(directory, out _,
                    buffer, sizeof(uint), 71); // FileCaseSensitiveInformation.
                Assert.SkipUnless(status == WindowsStablePathCustody.NativeMethods.StatusSuccess,
                    $"Case-sensitive directories are unavailable (NTSTATUS 0x{status:X8}).");
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        TestFiles.WriteAllBytes(Path.Combine(root, "A.bin"), [1]);
        TestFiles.WriteAllBytes(Path.Combine(root, "a.bin"), [2]);
        Assert.Equal(2, Directory.GetFiles(root).Length);
        using (SafeFileHandle directory = OpenProbe(root, directory: true,
            WindowsStablePathCustody.NativeMethods.ShareRead | WindowsStablePathCustody.NativeMethods.ShareWrite |
                WindowsStablePathCustody.NativeMethods.ShareDelete))
        {
            foreach (string name in new[] { "A.bin", "a.bin" })
            {
                int status = WindowsStablePathCustody.OpenRelative(directory, name, false, false, false,
                    false, false, out SafeFileHandle child);
                using (child)
                {
                    Assert.Equal(WindowsStablePathCustody.NativeMethods.StatusSuccess, status);
                }
            }
        }
        WindowsStableCustodyResult acquired = Acquire("immutable", root, TestContext.Current.CancellationToken);
        using (acquired.Custody)
        {
            AssertFailure(acquired, WindowsStableCustodyIssue.Changed);
        }
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>Root children are opened in ordinal order before any queued descendant is visited.</summary>
    [Fact]
    public void CaptureVisitsOrdinalSiblingsBeforeQueuedDescendants()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string root = Directory.CreateDirectory(workspace.GetPath("case/tree/a-directory")).Parent!.FullName;
        string sibling = workspace.GetPath("case/tree/b.bin");
        TestFiles.WriteAllBytes(sibling, [2]);
        string target = Directory.CreateDirectory(workspace.GetPath("target")).FullName;
        string descendant = workspace.GetPath("case/tree/a-directory/child-link");
        string link = workspace.GetPath("case/tree/z-link");
        TestSymbolicLinks.CreateDirectoryOrSkip(descendant, target);
        TestSymbolicLinks.CreateDirectoryOrSkip(link, target);
        using (var blocker = new FileStream(sibling, FileMode.Open, FileAccess.Write, FileShare.Read))
        {
            WindowsStableCustodyResult acquired = Acquire("immutable", root, TestContext.Current.CancellationToken);
            using (acquired.Custody)
            {
                AssertFailure(acquired, WindowsStableCustodyIssue.Contended);
            }
        }
        Directory.Delete(descendant);
        Directory.Delete(link);
        AssertReleasedFixture(workspace.GetPath("case"));
    }
}
