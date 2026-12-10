// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Microsoft.Win32.SafeHandles;
using Nvt.Core.Files.Windows;
using Nvt.Core.Launcher.Contracts;
using Xunit;
using TestFiles = Nvt.Core.TestSupport.TestFiles;
using SharedTestWorkspace = Nvt.Core.TestSupport.TestWorkspace;

namespace Nvt.Core.Tests.Files.Windows;

public sealed partial class WindowsStablePathCustodyAcquisitionContractTests
{
    /// <summary>Invalid names return InvalidPath before opening either version-tree parent.</summary>
    [Theory]
    [InlineData("1.0.0", "../staging", "versions")]
    [InlineData("1.0.0", ".staging", "../versions")]
    [InlineData("1.0.0", "", "versions")]
    [InlineData("1.0.0", ".staging", "")]
    [InlineData("../1.0.0", ".staging", "versions")]
    [InlineData("", ".staging", "versions")]
    public void InvalidVersionTreeNamesAcquireNoParents(string version, string staging, string versions)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string managed = Directory.CreateDirectory(workspace.GetPath("case/managed")).FullName;
        Assert.Equal(WindowsStableCustodyIssue.None, WindowsStableRelativeWriteRoot.TryAcquire(managed, out var acquired));
        using WindowsStableRelativeWriteRoot root = acquired!;

        WindowsStableCustodyIssue issue = root.TryCreateVersionTree(version, staging, versions,
            new(1, 1, 1, new(1, 1, 1)), 512, ContractValidation.IsSafeRelativePath, null, out var created);
        using WindowsStableRelativeWriteTree? tree = created;
        Assert.Equal(WindowsStableCustodyIssue.InvalidPath, issue);

        Assert.Null(tree);
        Assert.Empty(Directory.EnumerateFileSystemEntries(managed));
    }

    /// <summary>Invalid parent names return before reservation validation can throw.</summary>
    [Theory]
    [InlineData("../staging", "versions")]
    [InlineData(".staging", "../versions")]
    public void InvalidVersionTreeParentNamePrecedesInvalidLimits(string staging, string versions)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string managed = Directory.CreateDirectory(workspace.GetPath("case/managed")).FullName;
        Assert.Equal(WindowsStableCustodyIssue.None, WindowsStableRelativeWriteRoot.TryAcquire(managed, out var acquired));
        using WindowsStableRelativeWriteRoot root = acquired!;

        WindowsStableCustodyIssue issue = root.TryCreateVersionTree("1.0.0", staging, versions,
            default, 512, ContractValidation.IsSafeRelativePath, null, out var created);
        using WindowsStableRelativeWriteTree? tree = created;
        Assert.Equal(WindowsStableCustodyIssue.InvalidPath, issue);

        Assert.Null(tree);
        Assert.Empty(Directory.EnumerateFileSystemEntries(managed));
    }

    /// <summary>Reservation validation still throws before checking the version component.</summary>
    [Fact]
    public void InvalidVersionTreeLimitsPrecedeInvalidVersionName()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string managed = Directory.CreateDirectory(workspace.GetPath("case/managed")).FullName;
        Assert.Equal(WindowsStableCustodyIssue.None, WindowsStableRelativeWriteRoot.TryAcquire(managed, out var acquired));
        using WindowsStableRelativeWriteRoot root = acquired!;

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => root.TryCreateVersionTree("../1.0.0",
            ".staging", "versions", default, 512, ContractValidation.IsSafeRelativePath, null, out _));

        Assert.Equal(nameof(WindowsStableTreeLimits.MaximumFiles), error.ParamName);
        Assert.Empty(Directory.EnumerateFileSystemEntries(managed));
    }

    /// <summary>Both opens run before a contended parent returns, and every opened handle is released.</summary>
    [Theory]
    [InlineData(".staging", "versions")]
    [InlineData("versions", ".staging")]
    public void ContendedVersionTreeParentReleasesBothHandles(string blockedName, string otherName)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string managed = Directory.CreateDirectory(workspace.GetPath("case/managed")).FullName;
        string blocked = Directory.CreateDirectory(Path.Combine(managed, blockedName)).FullName;
        Assert.Equal(WindowsStableCustodyIssue.None, WindowsStableRelativeWriteRoot.TryAcquire(managed, out var acquired));
        using (WindowsStableRelativeWriteRoot root = acquired!)
        {
            using SafeFileHandle blocker = OpenProbe(blocked, directory: true);
            WindowsStableCustodyIssue issue = root.TryCreateVersionTree("1.0.0", ".staging", "versions",
                new(1, 1, 1, new(1, 1, 1)), 512, ContractValidation.IsSafeRelativePath, null, out var created);
            using WindowsStableRelativeWriteTree? tree = created;
            Assert.Equal(WindowsStableCustodyIssue.Contended, issue);
            Assert.Null(tree);
            Assert.True(Directory.Exists(Path.Combine(managed, otherName)));
            Assert.Empty(Directory.EnumerateFileSystemEntries(Path.Combine(managed, otherName)));
        }
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>A wrong-type parent returns ReparsePoint and releases the successfully opened other parent.</summary>
    [Theory]
    [InlineData(".staging", "versions")]
    [InlineData("versions", ".staging")]
    public void WrongTypeVersionTreeParentReleasesBothHandles(string fileName, string otherName)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string managed = Directory.CreateDirectory(workspace.GetPath("case/managed")).FullName;
        TestFiles.WriteAllText(Path.Combine(managed, fileName), "foreign");
        Assert.Equal(WindowsStableCustodyIssue.None, WindowsStableRelativeWriteRoot.TryAcquire(managed, out var acquired));
        using (WindowsStableRelativeWriteRoot root = acquired!)
        {
            WindowsStableCustodyIssue issue = root.TryCreateVersionTree("1.0.0", ".staging", "versions",
                new(1, 1, 1, new(1, 1, 1)), 512, ContractValidation.IsSafeRelativePath, null, out var created);
            using WindowsStableRelativeWriteTree? tree = created;
            Assert.Equal(WindowsStableCustodyIssue.ReparsePoint, issue);
            Assert.Null(tree);
            Assert.True(Directory.Exists(Path.Combine(managed, otherName)));
            Assert.Empty(Directory.EnumerateFileSystemEntries(Path.Combine(managed, otherName)));
            Assert.Equal("foreign".Length, new FileInfo(Path.Combine(managed, fileName)).Length);
        }
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>Linked parents are rejected without creating a staging root or retaining either parent handle.</summary>
    [Theory]
    [InlineData(".staging")]
    [InlineData("versions")]
    public void LinkedVersionTreeParentReleasesBothHandles(string linkedName)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string managed = Directory.CreateDirectory(workspace.GetPath("case/managed")).FullName;
        string outside = Directory.CreateDirectory(workspace.GetPath("outside")).FullName;
        string link = Path.Combine(managed, linkedName);
        TestSymbolicLinks.CreateDirectoryOrSkip(link, outside);
        Assert.Equal(WindowsStableCustodyIssue.None, WindowsStableRelativeWriteRoot.TryAcquire(managed, out var acquired));
        using (WindowsStableRelativeWriteRoot root = acquired!)
        {
            WindowsStableCustodyIssue issue = root.TryCreateVersionTree("1.0.0", ".staging", "versions",
                new(1, 1, 1, new(1, 1, 1)), 512, ContractValidation.IsSafeRelativePath, null, out var created);
            using WindowsStableRelativeWriteTree? tree = created;
            Assert.Equal(WindowsStableCustodyIssue.ReparsePoint, issue);
            Assert.Null(tree);
            Assert.Equal(new WindowsStableOpenFailure("CheckType", linkedName, 0), root.LastFailure);
            Assert.Empty(Directory.EnumerateFileSystemEntries(outside));
        }
        using (SafeFileHandle probe = OpenProbe(link, directory: true))
        {
            Assert.False(WindowsStablePathCustody.HasExpectedType(probe, directory: true));
        }
        Directory.Delete(link);
        AssertReleasedFixture(workspace.GetPath("case"));
    }

    /// <summary>A wrong-type parent does not prevent the other open, and staging failures retain priority.</summary>
    [Theory]
    [InlineData(".staging", "versions", (int)WindowsStableCustodyIssue.ReparsePoint)]
    [InlineData("versions", ".staging", (int)WindowsStableCustodyIssue.Contended)]
    public void VersionTreeParentFailuresKeepFirstStatus(string fileName, string blockedName, int expected)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = SharedTestWorkspace.Create();
        string managed = Directory.CreateDirectory(workspace.GetPath("case/managed")).FullName;
        TestFiles.WriteAllText(Path.Combine(managed, fileName), "foreign");
        string blocked = Directory.CreateDirectory(Path.Combine(managed, blockedName)).FullName;
        Assert.Equal(WindowsStableCustodyIssue.None, WindowsStableRelativeWriteRoot.TryAcquire(managed, out var acquired));
        using (WindowsStableRelativeWriteRoot root = acquired!)
        {
            using SafeFileHandle blocker = OpenProbe(blocked, directory: true);
            WindowsStableCustodyIssue issue = root.TryCreateVersionTree("1.0.0", ".staging", "versions",
                new(1, 1, 1, new(1, 1, 1)), 512, ContractValidation.IsSafeRelativePath, null, out var created);
            using WindowsStableRelativeWriteTree? tree = created;
            Assert.Equal((WindowsStableCustodyIssue)expected, issue);
            Assert.Null(tree);
            Assert.Equal("foreign".Length, new FileInfo(Path.Combine(managed, fileName)).Length);
        }
        AssertReleasedFixture(workspace.GetPath("case"));
    }
}
