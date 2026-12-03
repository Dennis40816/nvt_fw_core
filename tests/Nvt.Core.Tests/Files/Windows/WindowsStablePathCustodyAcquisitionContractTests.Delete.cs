// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
using Nvt.Core.Files.Windows;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Launcher.Repository;
using Xunit;
using SharedTestWorkspace = Nvt.Core.TestSupport.TestWorkspace;

namespace Nvt.Core.Tests.Files.Windows;

public sealed partial class WindowsStablePathCustodyAcquisitionContractTests
{
    /// <summary>Both exact-entry acquisitions validate paths before checking the entry cancellation token.</summary>
    [Theory]
    [InlineData("file")]
    [InlineData("tree")]
    public void DeleteAcquisitionPreservesValidationAndCancellationOrder(string kind)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows path validation is required.");
        using var workspace = SharedTestWorkspace.Create();
        string root = PrepareRoot(workspace, kind);
        var token = new CancellationToken(canceled: true);

        AssertFailure(AcquireDeleteEntry(kind, "relative", token), WindowsStableCustodyIssue.InvalidPath);
        AssertFailure(AcquireDeleteEntry(kind, null!, token), WindowsStableCustodyIssue.InvalidPath);
        var error = Assert.ThrowsAny<OperationCanceledException>(() => AcquireDeleteEntry(kind, root, token));
        Assert.Equal(token, error.CancellationToken);
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>Tree limits are validated before path validation, cancellation or native topology capture.</summary>
    [Fact]
    public void DeleteTreeLimitsKeepPrecedenceOverInvalidPathAndCancellation()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() =>
            WindowsStablePathCustody.TryAcquireDeleteCapableTree("relative", default,
                new CancellationToken(canceled: true)));
        Assert.Equal("MaximumFiles", error.ParamName);
    }

    /// <summary>Each entry point transfers all handles and retains its distinct custody root until disposal.</summary>
    [Theory]
    [InlineData("file")]
    [InlineData("tree")]
    public void DeleteAcquisitionTransfersTheCompleteInventory(string kind)
    {
        RepositoryFixture.RequireWindows();
        using var workspace = SharedTestWorkspace.Create();
        string root = PrepareRoot(workspace, kind);
        WindowsStableCustodyResult acquired = AcquireDeleteEntry(kind, root, TestContext.Current.CancellationToken);
        using WindowsStablePathCustody custody = Assert.IsType<WindowsStablePathCustody>(acquired.Custody);
        Assert.True(acquired.IsAcquired);
        Assert.False(acquired.IsExactChildMissing);
        Assert.Equal(WindowsStableCustodyIssue.None, acquired.Issue);
        string custodyRoot = kind == "file" ? Path.GetDirectoryName(root)! : root;
        Assert.Equal(custodyRoot, custody.RootPath);
        SafeFileHandle heldRoot = Assert.IsType<SafeFileHandle>(custody.RootDirectoryHandle);
        using (SafeFileHandle probe = OpenProbe(custodyRoot, directory: true,
                   shareMode: WindowsStablePathCustody.NativeMethods.ShareRead |
                       WindowsStablePathCustody.NativeMethods.ShareWrite | WindowsStablePathCustody.NativeMethods.ShareDelete))
        {
            Assert.True(custody.HasSameRootIdentity(probe));
        }
        string payload = kind == "file" ? root : Path.Combine(root, "a.bin");
        string relative = kind == "file" ? Path.GetFileName(root) : "a.bin";
        using (FileStream read = custody.OpenReadOnlyFile(relative)) Assert.Equal(1, read.ReadByte());
        Assert.Throws<IOException>(() => TestFiles.WriteAllBytes(payload, [9]));
        Assert.Throws<IOException>(() => Directory.Move(workspace.GetPath("case"), workspace.GetPath("blocked")));
        Assert.Throws<IOException>(() =>
        {
            using SafeFileHandle probe = OpenProbe(root, directory: kind == "tree");
        });
        Assert.False(heldRoot.IsClosed);
        custody.Dispose();
        Assert.True(heldRoot.IsClosed);
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>Only file acquisition marks an absent exact child; both release the held parent and ancestors.</summary>
    [Theory]
    [InlineData("file")]
    [InlineData("tree")]
    public void DeleteAcquisitionKeepsDistinctExactMissingResults(string kind)
    {
        RepositoryFixture.RequireWindows();
        using var workspace = SharedTestWorkspace.Create();
        Directory.CreateDirectory(workspace.GetPath("case/parent"));
        var acquired = AcquireDeleteEntry(kind, workspace.GetPath("case/parent/missing"),
            TestContext.Current.CancellationToken);
        using (acquired.Custody)
        {
            AssertFailure(acquired, WindowsStableCustodyIssue.Unavailable);
            Assert.Equal(kind == "file", acquired.IsExactChildMissing);
        }
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>Missing and contended ancestors preserve the issue and release all earlier ancestor handles.</summary>
    [Theory]
    [InlineData("file", false)]
    [InlineData("tree", false)]
    [InlineData("file", true)]
    [InlineData("tree", true)]
    public void DeleteAcquisitionReleasesAncestorsBeforeCapture(string kind, bool contend)
    {
        RepositoryFixture.RequireWindows();
        using var workspace = SharedTestWorkspace.Create();
        string parent = Directory.CreateDirectory(workspace.GetPath("case/parent")).FullName;
        using (SafeFileHandle? blocker = contend ? OpenProbe(parent, directory: true) : null)
        {
            string path = Path.Combine(parent, "missing-parent", "child");
            var acquired = AcquireDeleteEntry(kind, path, TestContext.Current.CancellationToken);
            using (acquired.Custody)
            {
                AssertFailure(acquired, contend ? WindowsStableCustodyIssue.Contended : WindowsStableCustodyIssue.Unavailable);
                Assert.False(acquired.IsExactChildMissing);
            }
        }
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>Exact-root contention releases ancestors without treating the root as absent.</summary>
    [Theory]
    [InlineData("file")]
    [InlineData("tree")]
    public void DeleteAcquisitionReleasesAncestorsAfterRootOpenFailure(string kind)
    {
        RepositoryFixture.RequireWindows();
        using var workspace = SharedTestWorkspace.Create();
        string root = PrepareRoot(workspace, kind);
        using (SafeFileHandle blocker = OpenProbe(root, directory: kind == "tree"))
        {
            var acquired = AcquireDeleteEntry(kind, root, TestContext.Current.CancellationToken);
            using (acquired.Custody)
            {
                AssertFailure(acquired, WindowsStableCustodyIssue.Contended);
                Assert.False(acquired.IsExactChildMissing);
            }
        }
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>Denied ancestors and exact roots share AccessDenied mapping and release acquired ancestors.</summary>
    [Theory]
    [InlineData("file", "ancestor")]
    [InlineData("tree", "ancestor")]
    [InlineData("file", "root")]
    [InlineData("tree", "root")]
    public void DeleteAcquisitionMapsDeniedAccessAndReleasesHandles(string kind, string deniedEntry)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows access rules are required.");
            return;
        }
        RepositoryFixture.RequireWindows();
        using var workspace = SharedTestWorkspace.Create();
        string root = PrepareRoot(workspace, kind);
        string denied = deniedEntry == "ancestor" ? workspace.GetPath("case") : root;
        FileSystemInfo entry = File.Exists(denied) ? new FileInfo(denied) : new DirectoryInfo(denied);
        FileSystemSecurity security = entry is FileInfo file ? file.GetAccessControl() : ((DirectoryInfo)entry).GetAccessControl();
        using var identity = WindowsIdentity.GetCurrent();
        var deny = new FileSystemAccessRule(identity.User!, FileSystemRights.ReadData, AccessControlType.Deny);
        security.AddAccessRule(deny);
        try
        {
            SetDeleteFixtureAccess(entry, security);
            var acquired = AcquireDeleteEntry(kind, root, TestContext.Current.CancellationToken);
            using (acquired.Custody)
            {
                AssertFailure(acquired, WindowsStableCustodyIssue.AccessDenied);
                Assert.False(acquired.IsExactChildMissing);
            }
        }
        finally
        {
            security.RemoveAccessRuleSpecific(deny);
            SetDeleteFixtureAccess(entry, security);
        }
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>A linked exact entry never transfers custody, regardless of the requested capture type.</summary>
    [Theory]
    [InlineData("file")]
    [InlineData("tree")]
    public void DeleteAcquisitionRejectsLinkedRootAndReleasesAncestors(string kind)
    {
        RepositoryFixture.RequireWindows();
        using var workspace = SharedTestWorkspace.Create();
        string root = PrepareRoot(workspace, kind);
        string link = workspace.GetPath("case/link");
        if (kind == "tree") CreateDirectoryLink(link, root);
        else
        {
            try
            {
                File.CreateSymbolicLink(link, root);
            }
            catch (UnauthorizedAccessException exception)
            {
                Assert.Skip($"Symbolic-link privilege is unavailable: {exception.Message}");
            }
        }
        var acquired = AcquireDeleteEntry(kind, link, TestContext.Current.CancellationToken);
        using (acquired.Custody) AssertFailure(acquired, WindowsStableCustodyIssue.ReparsePoint);
        if (kind == "tree") Directory.Delete(link);
        else File.Delete(link);
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    private static WindowsStableCustodyResult AcquireDeleteEntry(string kind, string path, CancellationToken token)
    {
        return kind == "file"
            ? WindowsStablePathCustody.TryAcquireDeleteCapableFile(path, token)
            : WindowsStablePathCustody.TryAcquireDeleteCapableTree(path, _limits, token);
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static void SetDeleteFixtureAccess(FileSystemInfo entry, FileSystemSecurity security)
    {
        if (entry is FileInfo file) file.SetAccessControl((FileSecurity)security);
        else ((DirectoryInfo)entry).SetAccessControl((DirectorySecurity)security);
    }
}
