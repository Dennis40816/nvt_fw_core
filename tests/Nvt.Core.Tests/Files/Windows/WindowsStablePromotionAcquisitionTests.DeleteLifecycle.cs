// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Nvt.Core.Files.Windows;
using Nvt.Core.TestSupport;
using Xunit;
using static Nvt.Core.Tests.Files.Windows.WindowsStablePathCustodyAcquisitionContractTests;
using SharedWorkspace = Nvt.Core.TestSupport.TestWorkspace;

namespace Nvt.Core.Tests.Files.Windows;

public sealed partial class WindowsStablePromotionAcquisitionTests
{
    /// <summary>Both entries transfer ancestors and captured files until the returned custody is disposed.</summary>
    [Theory]
    [InlineData("file")]
    [InlineData("tree")]
    public void DeleteAcquisitionTransfersTheCompleteHandleSet(string kind)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedWorkspace.Create();
        (string root, string payload) = PrepareDeleteFixture(workspace, kind);
        var acquired = AcquireDelete(kind, root, TestContext.Current.CancellationToken);
        using var custody = Assert.IsType<WindowsStablePathCustody>(acquired.Custody);
        Assert.True(acquired.IsAcquired);
        Assert.False(acquired.IsExactChildMissing);
        Assert.Equal(kind == "file" ? Path.GetDirectoryName(root) : root, custody.RootPath);
        var rootHandle = custody.RootDirectoryHandle;
        Assert.NotNull(rootHandle);
        Assert.False(rootHandle.IsClosed);
        Assert.True(custody.RevalidateClosedTree());
        string relative = kind == "file" ? "a.bin" : "nested/z.bin";
        string heldPayload = kind == "file" ? payload : workspace.GetPath("case/tree/nested/z.bin");
        Assert.Equal(heldPayload, custody.GetAbsoluteFilePath(relative));
        using (var read = custody.OpenReadOnlyFile(relative))
        {
            Assert.Equal(kind == "file" ? 1 : 2, read.Length);
        }
        Assert.Throws<IOException>(() => TestFiles.WriteAllBytes(payload, [9], FileShare.None));
        if (kind == "tree")
        {
            Assert.Throws<IOException>(() => TestFiles.WriteAllBytes(heldPayload, [9], FileShare.None));
        }
        Assert.Throws<IOException>(() => Directory.Move(workspace.RootPath, workspace.RootPath + ".held"));

        TestFiles.WriteAllBytes(Path.Combine(custody.RootPath, "late.bin"), [4]);
        Assert.False(custody.RevalidateClosedTree());
        custody.Dispose();
        Assert.True(rootHandle.IsClosed);
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>Entry cancellation rethrows the original token and leaves no ownership behind.</summary>
    [Theory]
    [InlineData("file")]
    [InlineData("tree")]
    public void DeleteAcquisitionPreCancellationReleasesFixture(string kind)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedWorkspace.Create();
        (string root, _) = PrepareDeleteFixture(workspace, kind);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        var error = Assert.ThrowsAny<OperationCanceledException>(() => AcquireDelete(kind, root, cancellation.Token));

        Assert.Equal(cancellation.Token, error.CancellationToken);
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>A failed intermediate ancestor releases the chain opened before it.</summary>
    [Theory]
    [InlineData("file", "missing")]
    [InlineData("tree", "missing")]
    [InlineData("file", "contended")]
    [InlineData("tree", "contended")]
    public void DeleteAcquisitionAncestorFailureReleasesEarlierHandles(string kind, string failure)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedWorkspace.Create();
        _ = PrepareDeleteFixture(workspace, kind);
        string parent = workspace.GetPath("case/tree/nested");
        using (var blocker = failure == "contended" ? OpenProbe(parent, directory: true) : null)
        {
            string root = Path.Combine(parent, failure == "missing" ? "missing/child" : "child");
            var acquired = AcquireDelete(kind, root, TestContext.Current.CancellationToken);
            using (acquired.Custody)
            {
                AssertDeleteFailure(acquired, failure == "missing"
                    ? WindowsStableCustodyIssue.Unavailable : WindowsStableCustodyIssue.Contended);
                Assert.False(acquired.IsExactChildMissing);
            }
        }
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>A rejected target open releases all ancestors for either entry.</summary>
    [Theory]
    [InlineData("file")]
    [InlineData("tree")]
    public void DeleteAcquisitionContendedTargetReleasesAncestors(string kind)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedWorkspace.Create();
        (string root, _) = PrepareDeleteFixture(workspace, kind);
        using (var blocker = OpenProbe(root, directory: kind == "tree"))
        {
            var acquired = AcquireDelete(kind, root, TestContext.Current.CancellationToken);
            using (acquired.Custody)
            {
                AssertDeleteFailure(acquired, WindowsStableCustodyIssue.Contended);
                Assert.False(acquired.IsExactChildMissing);
            }
        }
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>Exact absence is special only for files; neither result transfers ancestor custody.</summary>
    [Theory]
    [InlineData("file")]
    [InlineData("tree")]
    public void DeleteAcquisitionMissingTargetPreservesEntrySemantics(string kind)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedWorkspace.Create();
        _ = PrepareDeleteFixture(workspace, kind);
        var acquired = AcquireDelete(kind, workspace.GetPath("case/tree/missing"),
            TestContext.Current.CancellationToken);
        using (acquired.Custody)
        {
            AssertDeleteFailure(acquired, WindowsStableCustodyIssue.Unavailable);
            Assert.Equal(kind == "file", acquired.IsExactChildMissing);
        }
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>The opposite target type is rejected without transferring ancestor ownership.</summary>
    [Theory]
    [InlineData("file")]
    [InlineData("tree")]
    public void DeleteAcquisitionWrongTargetTypeReleasesAncestors(string kind)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedWorkspace.Create();
        _ = PrepareDeleteFixture(workspace, kind);
        string root = workspace.GetPath("case/wrong-type");
        if (kind == "file")
        {
            Directory.CreateDirectory(root);
        }
        else
        {
            TestFiles.WriteAllBytes(root, [1]);
        }
        var acquired = AcquireDelete(kind, root, TestContext.Current.CancellationToken);
        using (acquired.Custody)
        {
            AssertDeleteFailure(acquired, WindowsStableCustodyIssue.ReparsePoint);
            Assert.False(acquired.IsExactChildMissing);
        }
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>Denied target or ancestor access maps to AccessDenied and closes earlier acquisitions.</summary>
    [Theory]
    [InlineData("file", false)]
    [InlineData("tree", false)]
    [InlineData("file", true)]
    [InlineData("tree", true)]
    public void DeleteAcquisitionDeniedAccessReleasesAncestors(string kind, bool denyAncestor)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Windows native custody is required.");
            return;
        }
        using var workspace = SharedWorkspace.Create();
        (string root, _) = PrepareDeleteFixture(workspace, kind);
        FileSystemInfo denied = denyAncestor ? new DirectoryInfo(workspace.GetPath("case"))
            : kind == "file" ? new FileInfo(root) : new DirectoryInfo(root);
        FileSystemSecurity security = denied is DirectoryInfo directory
            ? directory.GetAccessControl() : ((FileInfo)denied).GetAccessControl();
        using var identity = WindowsIdentity.GetCurrent();
        var deny = new FileSystemAccessRule(identity.User!, FileSystemRights.ReadData, AccessControlType.Deny);
        security.AddAccessRule(deny);
        try
        {
            SetDeleteFixtureAccess(denied, security);
            var acquired = AcquireDelete(kind, root, TestContext.Current.CancellationToken);
            using (acquired.Custody)
            {
                AssertDeleteFailure(acquired, WindowsStableCustodyIssue.AccessDenied);
                Assert.False(acquired.IsExactChildMissing);
            }
        }
        finally
        {
            security.RemoveAccessRuleSpecific(deny);
            SetDeleteFixtureAccess(denied, security);
        }
        var restored = AcquireDelete(kind, root, TestContext.Current.CancellationToken);
        using (restored.Custody)
        {
            Assert.True(restored.IsAcquired);
        }
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>Tree limits validate before path and cancellation, while invalid file paths return immediately.</summary>
    [Fact]
    public void DeleteAcquisitionKeepsValidationPrecedence()
    {
        var canceled = new CancellationToken(canceled: true);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WindowsStablePathCustody.TryAcquireDeleteCapableTree("relative", default, canceled));
        Assert.Equal(WindowsStableCustodyIssue.InvalidPath,
            WindowsStablePathCustody.TryAcquireDeleteCapableTree("relative", new(1, 1, 1), canceled).Issue);
        Assert.Equal(WindowsStableCustodyIssue.InvalidPath,
            WindowsStablePathCustody.TryAcquireDeleteCapableFile("relative", canceled).Issue);
    }

    private static WindowsStableCustodyResult AcquireDelete(string kind, string root, CancellationToken token)
    {
        return kind switch
        {
            "file" => WindowsStablePathCustody.TryAcquireDeleteCapableFile(root, token),
            "tree" => WindowsStablePathCustody.TryAcquireDeleteCapableTree(root, new(8, 8, 32), token),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    private static (string Root, string Payload) PrepareDeleteFixture(SharedWorkspace workspace, string kind)
    {
        string tree = Directory.CreateDirectory(workspace.GetPath("case/tree/nested")).Parent!.FullName;
        string payload = Path.Combine(tree, kind == "file" ? "nested/a.bin" : "a.bin");
        payload = Path.GetFullPath(payload);
        TestFiles.WriteAllBytes(payload, [1]);
        if (kind == "tree")
        {
            TestFiles.WriteAllBytes(Path.Combine(tree, "nested", "z.bin"), [2, 3]);
        }
        return (kind == "file" ? payload : tree, payload);
    }

    [SupportedOSPlatform("windows")]
    private static void SetDeleteFixtureAccess(FileSystemInfo entry, FileSystemSecurity security)
    {
        if (entry is DirectoryInfo directory)
        {
            directory.SetAccessControl((DirectorySecurity)security);
        }
        else
        {
            ((FileInfo)entry).SetAccessControl((FileSecurity)security);
        }
    }

    private static void AssertDeleteFailure(WindowsStableCustodyResult acquired, WindowsStableCustodyIssue issue)
    {
        Assert.Null(acquired.Custody);
        Assert.False(acquired.IsAcquired);
        Assert.Equal(issue, acquired.Issue);
    }
}
