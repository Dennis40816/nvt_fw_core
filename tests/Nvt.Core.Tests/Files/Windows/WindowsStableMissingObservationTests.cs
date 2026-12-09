// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Files.Windows;
using Nvt.Core.TestSupport;
using Nvt.Core.Tests.Launcher.Repository;
using Xunit;
using SharedWorkspace = Nvt.Core.TestSupport.TestWorkspace;

namespace Nvt.Core.Tests.Files.Windows;

/// <summary>Checks exact-missing observations through the existing file and tree entry points.</summary>
public sealed class WindowsStableMissingObservationTests
{
    /// <summary>Only exact absence succeeds; a present entry of either type is retained and all handles close.</summary>
    [Theory]
    [InlineData("file", "missing")]
    [InlineData("file", "file")]
    [InlineData("file", "directory")]
    [InlineData("directory", "missing")]
    [InlineData("directory", "file")]
    [InlineData("directory", "directory")]
    public void ExistingEntryPointsDistinguishExactAbsence(string kind, string state)
    {
        RepositoryFixture.RequireWindows();
        using var workspace = SharedWorkspace.Create();
        string parent = Directory.CreateDirectory(workspace.GetPath("parent")).FullName;
        string path = Path.Combine(parent, "child");
        if (state == "file") TestFiles.WriteAllBytes(path, [1]);
        if (state == "directory") Directory.CreateDirectory(path);

        Assert.Equal(state == "missing", ObserveMissing(kind, path, TestContext.Current.CancellationToken));
        Assert.Equal(state != "missing", Path.Exists(path));
        Directory.Move(parent, parent + ".released");
    }

    /// <summary>File observation rejects a missing ancestor rather than claiming exact child absence.</summary>
    [Fact]
    public void FileObserverRequiresHeldParent()
    {
        RepositoryFixture.RequireWindows();
        using var workspace = SharedWorkspace.Create();
        string parent = Directory.CreateDirectory(workspace.GetPath("parent")).FullName;

        Assert.False(WindowsStablePathCustody.TryObserveExactMissingFile(
            Path.Combine(parent, "missing-parent", "child"), TestContext.Current.CancellationToken));
        Directory.Move(parent, parent + ".released");
    }

    /// <summary>Oversized paths are rejected during normalization, before any native probe can throw.</summary>
    [Fact]
    public void FileObserverRejectsOversizedPathBeforeAcquisition()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows path normalization is required.");
        using var workspace = SharedWorkspace.Create();
        string parent = Directory.CreateDirectory(workspace.GetPath("parent")).FullName;
        string path = Path.Combine(parent, new string('n', 32768));

        Assert.False(WindowsStablePathCustody.TryObserveExactMissingFile(
            path, TestContext.Current.CancellationToken));
        Directory.Move(parent, parent + ".released");
    }

    /// <summary>The file observer checks cancellation only after path validation, before acquiring ancestors.</summary>
    [Fact]
    public void FileObserverPreservesCancellationAndInvalidPathOrder()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedWorkspace.Create();
        string parent = Directory.CreateDirectory(workspace.GetPath("parent")).FullName;
        var cancelled = new CancellationToken(canceled: true);

        Assert.False(WindowsStablePathCustody.TryObserveExactMissingFile("relative", cancelled));
        Assert.False(WindowsStablePathCustody.TryObserveExactMissingFile(null!, cancelled));
        Assert.ThrowsAny<OperationCanceledException>(() => WindowsStablePathCustody.TryObserveExactMissingFile(
            Path.Combine(parent, "child"), cancelled));
        Directory.Move(parent, parent + ".released");
    }

    /// <summary>Linked parents cannot supply an exact missing-file proof.</summary>
    [Fact]
    public void FileObserverRejectsLinkedParentAndReleasesAncestors()
    {
        RepositoryFixture.RequireWindows();
        using var workspace = SharedWorkspace.Create();
        string parent = Directory.CreateDirectory(workspace.GetPath("parent")).FullName;
        string target = Directory.CreateDirectory(workspace.GetPath("target")).FullName;
        string link = Path.Combine(parent, "link");
        try
        {
            Directory.CreateSymbolicLink(link, target);
        }
        catch (UnauthorizedAccessException exception)
        {
            Assert.Skip($"Symbolic-link privilege is unavailable: {exception.Message}");
        }

        Assert.False(WindowsStablePathCustody.TryObserveExactMissingFile(
            Path.Combine(link, "child"), TestContext.Current.CancellationToken));
        Assert.Empty(Directory.EnumerateFileSystemEntries(target));
        Directory.Move(parent, parent + ".released");
    }

    private static bool ObserveMissing(string kind, string path, CancellationToken cancellationToken)
    {
        if (kind == "file")
        {
            return WindowsStablePathCustody.TryObserveExactMissingFile(path, cancellationToken);
        }
        // The directory confirmation is private; use its existing acquisition caller without adding a seam.
        var acquired = WindowsStablePathCustody.TryAcquireImmutableTreeOrExactMissing(
            path, new WindowsStableTreeLimits(1, 1, 1), cancellationToken);
        using (acquired.Custody)
        {
            return acquired.IsExactChildMissing;
        }
    }
}
