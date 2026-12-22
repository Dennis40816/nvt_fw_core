// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Files.Windows;
using Nvt.Core.TestSupport;
using Xunit;
using SharedTestWorkspace = Nvt.Core.TestSupport.TestWorkspace;
using static Nvt.Core.Tests.Files.Windows.WindowsStablePathCustodyAcquisitionContractTests;

namespace Nvt.Core.Tests.Files.Windows;

/// <summary>Checks deletion custody refusals and exact rollback without losing caller ownership.</summary>
public sealed class WindowsStableDeletionRefusalTests
{
    private static readonly WindowsStableTreeLimits _limits = new(2, 1, 16);

    /// <summary>Only a missing leaf below an existing parent supplies exact absence evidence.</summary>
    [Theory]
    [InlineData("missing", true)]
    [InlineData("missing-parent/missing", false)]
    public void DeleteCapableFileDistinguishesMissingParent(string relative, bool exactMissing)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string parent = Directory.CreateDirectory(workspace.GetPath("parent")).FullName;
        string path = workspace.GetPath("parent/" + relative);

        var acquired = WindowsStablePathCustody.TryAcquireDeleteCapableFile(path,
            TestContext.Current.CancellationToken);
        using (acquired.Custody)
        {
            Assert.Null(acquired.Custody);
            Assert.Equal(WindowsStableCustodyIssue.Unavailable, acquired.Issue);
            Assert.Equal(exactMissing, acquired.IsExactChildMissing);
        }
        Assert.False(Path.Exists(path));
        Assert.Empty(Directory.EnumerateFileSystemEntries(parent));
        Directory.Move(parent, parent + ".released");
    }

    /// <summary>A missing tree or ancestor cannot provide custody for deletion.</summary>
    [Theory]
    [InlineData("missing")]
    [InlineData("missing-parent/missing")]
    public void DeleteCapableTreeRefusesMissingPath(string relative)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string parent = Directory.CreateDirectory(workspace.GetPath("parent")).FullName;
        string path = workspace.GetPath("parent/" + relative);

        var acquired = WindowsStablePathCustody.TryAcquireDeleteCapableTree(path, _limits,
            TestContext.Current.CancellationToken);
        using (acquired.Custody)
        {
            Assert.Null(acquired.Custody);
            Assert.Equal(WindowsStableCustodyIssue.Unavailable, acquired.Issue);
        }
        Assert.False(Path.Exists(path));
        Assert.Empty(Directory.EnumerateFileSystemEntries(parent));
        Directory.Move(parent, parent + ".released");
    }

    /// <summary>A directory cannot be acquired as an exact deletable file and stays intact.</summary>
    [Fact]
    public void DeleteCapableFilePreservesDirectoryOfWrongKind()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string root = Directory.CreateDirectory(workspace.GetPath("tree")).FullName;
        string payload = Path.Combine(root, "payload");
        TestFiles.WriteAllBytes(payload, [1]);

        var acquired = WindowsStablePathCustody.TryAcquireDeleteCapableFile(root,
            TestContext.Current.CancellationToken);
        using (acquired.Custody)
        {
            Assert.Null(acquired.Custody);
            Assert.False(acquired.IsExactChildMissing);
        }
        Assert.Equal([1], TestFiles.ReadAllBytes(payload));
        Directory.Move(root, root + ".released");
    }

    /// <summary>A regular file cannot be acquired as a tree and remains available to its owner.</summary>
    [Fact]
    public void DeleteCapableTreePreservesFileOfWrongKind()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string payload = workspace.GetPath("payload");
        TestFiles.WriteAllBytes(payload, [1]);

        var acquired = WindowsStablePathCustody.TryAcquireDeleteCapableTree(payload, _limits,
            TestContext.Current.CancellationToken);
        using (acquired.Custody)
        {
            Assert.Null(acquired.Custody);
            Assert.False(acquired.IsExactChildMissing);
        }
        Assert.Equal([1], TestFiles.ReadAllBytes(payload));
        TestFiles.Move(payload, payload + ".released");
    }

    /// <summary>Relative input grants no authority to acquire a file for deletion.</summary>
    [Fact]
    public void DeleteCapableFileRejectsRelativePath()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");

        var acquired = WindowsStablePathCustody.TryAcquireDeleteCapableFile("relative/payload",
            TestContext.Current.CancellationToken);
        using (acquired.Custody)
        {
            Assert.Null(acquired.Custody);
            Assert.Equal(WindowsStableCustodyIssue.InvalidPath, acquired.Issue);
        }
    }

    /// <summary>An existing writer blocks file custody without retaining its ancestors.</summary>
    [Fact]
    public void DeleteCapableFileRefusesWriterAndReleasesAncestors()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string parent = Directory.CreateDirectory(workspace.GetPath("parent")).FullName;
        string payload = Path.Combine(parent, "payload");
        TestFiles.WriteAllBytes(payload, [1]);

        using (var blocker = new FileStream(payload, FileMode.Open, FileAccess.Write, FileShare.Read))
        {
            var acquired = WindowsStablePathCustody.TryAcquireDeleteCapableFile(payload,
                TestContext.Current.CancellationToken);
            using (acquired.Custody)
            {
                Assert.Null(acquired.Custody);
                Assert.Equal(WindowsStableCustodyIssue.Contended, acquired.Issue);
            }
        }
        Assert.Equal([1], TestFiles.ReadAllBytes(payload));
        Directory.Move(parent, parent + ".released");
    }

    /// <summary>A late locked child releases the earlier captured file and the entire parent chain.</summary>
    [Fact]
    public void DeleteCapableTreeRefusesLockedChildAndReleasesPartialCapture()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string root = Directory.CreateDirectory(workspace.GetPath("tree")).FullName;
        string first = Path.Combine(root, "a");
        string last = Path.Combine(root, "z");
        TestFiles.WriteAllBytes(first, [1]);
        TestFiles.WriteAllBytes(last, [2]);

        using (var blocker = new FileStream(last, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var acquired = WindowsStablePathCustody.TryAcquireDeleteCapableTree(root, _limits,
                TestContext.Current.CancellationToken);
            using (acquired.Custody)
            {
                Assert.Null(acquired.Custody);
                Assert.Equal(WindowsStableCustodyIssue.Contended, acquired.Issue);
            }
        }
        Assert.Equal([1], TestFiles.ReadAllBytes(first));
        Assert.Equal([2], TestFiles.ReadAllBytes(last));
        TestFiles.WriteAllBytes(first, [3]);
        Directory.Move(root, root + ".released");
    }

    /// <summary>A reader without delete sharing blocks exact deletion while preserving the file.</summary>
    [Fact]
    public void HeldFileDeletionRefusesReaderWithoutDeleteSharing()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string payload = workspace.GetPath("payload");
        TestFiles.WriteAllBytes(payload, [1]);
        var acquired = WindowsStablePathCustody.TryAcquireDeleteCapableFile(payload,
            TestContext.Current.CancellationToken);
        using (var custody = Assert.IsType<WindowsStablePathCustody>(acquired.Custody))
        using (var blocker = new FileStream(payload, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Equal(WindowsStableCustodyIssue.Contended,
                custody.TryDeleteHeldEntry("payload", directory: false));
        }
        Assert.Equal([1], TestFiles.ReadAllBytes(payload));
        TestFiles.Move(payload, payload + ".released");
    }

    /// <summary>Caller cancellation propagates before delete-capable acquisition opens any handles.</summary>
    [Fact]
    public void DeleteCapableFilePropagatesCancellation()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string payload = workspace.GetPath("payload");
        TestFiles.WriteAllBytes(payload, [1]);
        var token = new CancellationToken(canceled: true);

        var error = Assert.ThrowsAny<OperationCanceledException>(() =>
            WindowsStablePathCustody.TryAcquireDeleteCapableFile(payload, token));

        Assert.Equal(token, error.CancellationToken);
        Assert.Equal([1], TestFiles.ReadAllBytes(payload));
        TestFiles.Move(payload, payload + ".released");
    }

    /// <summary>A reader acquired after the snapshot blocks rollback and all captured entries survive.</summary>
    [Fact]
    public void OwnedTreeRollbackRefusesLockedChildAndReleasesCapture()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string root = Directory.CreateDirectory(workspace.GetPath("tree")).FullName;
        string first = Path.Combine(root, "a");
        string last = Path.Combine(root, "z");
        TestFiles.WriteAllBytes(first, [1]);
        TestFiles.WriteAllBytes(last, [2]);
        WindowsStableOwnedTreeSnapshot snapshot = Snapshot(root);

        using (var held = OpenProbe(root, directory: true, (uint)(FileShare.ReadWrite | FileShare.Delete)))
        using (var blocker = new FileStream(last, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Equal(WindowsStableCustodyIssue.Contended,
                WindowsStablePathCustody.TryDeleteExactTreeFromHeldDirectory(root, held, snapshot, _limits,
                    TestContext.Current.CancellationToken));
            Assert.False(held.IsClosed);
        }
        Assert.Equal([1], TestFiles.ReadAllBytes(first));
        Assert.Equal([2], TestFiles.ReadAllBytes(last));
        TestFiles.WriteAllBytes(first, [3]);
        Directory.Move(root, root + ".released");
    }

    /// <summary>A removed child invalidates the owned snapshot and rollback preserves its surviving sibling.</summary>
    [Fact]
    public void OwnedTreeRollbackRefusesRemovedChild()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string root = Directory.CreateDirectory(workspace.GetPath("tree")).FullName;
        string survivor = Path.Combine(root, "a");
        string removed = Path.Combine(root, "z");
        TestFiles.WriteAllBytes(survivor, [1]);
        TestFiles.WriteAllBytes(removed, [2]);
        WindowsStableOwnedTreeSnapshot snapshot = Snapshot(root);
        File.Delete(removed);

        using (var held = OpenProbe(root, directory: true, (uint)(FileShare.ReadWrite | FileShare.Delete)))
        {
            Assert.Equal(WindowsStableCustodyIssue.Changed,
                WindowsStablePathCustody.TryDeleteExactTreeFromHeldDirectory(root, held, snapshot, _limits,
                    TestContext.Current.CancellationToken));
            Assert.False(held.IsClosed);
        }
        Assert.False(File.Exists(removed));
        Assert.Equal([1], TestFiles.ReadAllBytes(survivor));
        TestFiles.WriteAllBytes(survivor, [3]);
        Directory.Move(root, root + ".released");
    }

    /// <summary>Cancellation of direct rollback propagates without consuming the borrowed root or deleting data.</summary>
    [Fact]
    public void OwnedTreeRollbackPropagatesCancellation()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string root = Directory.CreateDirectory(workspace.GetPath("tree")).FullName;
        string payload = Path.Combine(root, "payload");
        TestFiles.WriteAllBytes(payload, [1]);
        WindowsStableOwnedTreeSnapshot snapshot = Snapshot(root);
        var token = new CancellationToken(canceled: true);

        using (var held = OpenProbe(root, directory: true, (uint)(FileShare.ReadWrite | FileShare.Delete)))
        {
            var error = Assert.ThrowsAny<OperationCanceledException>(() =>
                WindowsStablePathCustody.TryDeleteExactTreeFromHeldDirectory(root, held, snapshot, _limits, token));
            Assert.Equal(token, error.CancellationToken);
            Assert.False(held.IsClosed);
        }
        Assert.Equal([1], TestFiles.ReadAllBytes(payload));
        Directory.Move(root, root + ".released");
    }

    private static WindowsStableOwnedTreeSnapshot Snapshot(string root)
    {
        var acquired = WindowsStablePathCustody.TryAcquireDeleteCapableTree(root, _limits,
            TestContext.Current.CancellationToken);
        using var custody = Assert.IsType<WindowsStablePathCustody>(acquired.Custody);
        Assert.True(custody.TryCreateOwnedSnapshot(out var snapshot));
        return snapshot!;
    }
}
