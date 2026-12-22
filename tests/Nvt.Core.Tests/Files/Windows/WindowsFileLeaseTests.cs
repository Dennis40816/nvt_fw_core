// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Files.Windows;
using Xunit;

using TestFiles = Nvt.Core.TestSupport.TestFiles;

namespace Nvt.Core.Tests.Files.Windows;

/// <summary>Checks the public lease: accepted paths, rejected links, held locks and release.</summary>
public sealed class WindowsFileLeaseTests
{
    /// <summary>The stream reads the held file and cannot write it.</summary>
    [Fact]
    public void StreamReadsTheHeldFile()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = new TestWorkspace();
        string file = workspace.Write("folder/input.bin", [1, 2, 3]);

        using WindowsFileLease lease = Assert.IsType<WindowsFileLease>(WindowsFileLease.TryAcquire(file));

        Assert.True(lease.Stream.CanRead);
        Assert.False(lease.Stream.CanWrite);
        byte[] bytes = new byte[3];
        lease.Stream.ReadExactly(bytes);
        Assert.Equal([1, 2, 3], bytes);
        Assert.Equal(-1, lease.Stream.ReadByte());
    }

    /// <summary>Only a fully qualified local file path without a device prefix or a data stream is accepted.</summary>
    [Fact]
    public void RejectsPathsThatAreNotLocalAbsoluteFiles()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = new TestWorkspace();
        string file = workspace.Write("input.bin", [1]);
        string drive = Path.GetPathRoot(file)!;
        string[] rejected =
        [
            "",
            "input.bin",
            drive,
            drive[..2] + "input.bin",
            @"\\localhost\" + drive[0] + "$" + file[2..],
            @"\\?\" + file,
            @"\??\" + file,
            file + ":stream",
            workspace.Root,
            workspace.PathFor("missing.bin"),
            workspace.PathFor("missing/input.bin"),
        ];

        foreach (string path in rejected)
        {
            using WindowsFileLease? lease = WindowsFileLease.TryAcquire(path);
            Assert.True(lease is null, path);
        }
    }

    /// <summary>A link as the file itself or as an ancestor folder is rejected.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectsLinkAtTheFileOrAnAncestor(bool linkedFolder)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = new TestWorkspace();
        string target = workspace.Write("target/input.bin", [1]);
        string path;
        if (linkedFolder)
        {
            TestSymbolicLinks.CreateDirectoryOrSkip(workspace.PathFor("link"), workspace.PathFor("target"));
            path = workspace.PathFor("link/input.bin");
        }
        else
        {
            path = workspace.PathFor("link.bin");
            TestSymbolicLinks.CreateFileOrSkip(path, target);
        }

        using WindowsFileLease? lease = WindowsFileLease.TryAcquire(path);

        Assert.Null(lease);
    }

    /// <summary>A link exchanged for the file after the ancestors are held cannot borrow the lease from its target.</summary>
    [Fact]
    public void RejectsFileSwappedForLinkDuringAcquisition()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = new TestWorkspace();
        string file = workspace.Write("input.bin", [1]);
        string target = workspace.Write("target.bin", [1]);
        bool swapped = false;

        using WindowsFileLease? lease = WindowsFileLease.TryAcquire(file, stage =>
        {
            if (stage == WindowsStableCustodyStage.BeforeRootOpen)
            {
                File.Delete(file);
                TestSymbolicLinks.CreateFileOrSkip(file, target);
                swapped = true;
            }
        });

        Assert.True(swapped);
        Assert.Null(lease);
    }

    /// <summary>A file that another handle can still write is not leased.</summary>
    [Fact]
    public void ReturnsNullWhileTheFileIsOpenForWriting()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = new TestWorkspace();
        string file = workspace.Write("input.bin", [1]);
        using var writer = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);

        using WindowsFileLease? lease = WindowsFileLease.TryAcquire(file);

        Assert.Null(lease);
    }

    /// <summary>The file and its ancestors stay locked until the lease, not only its stream, is disposed.</summary>
    [Fact]
    public void LocksFileAndAncestorsUntilDisposed()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows native custody is required.");
        using var workspace = new TestWorkspace();
        string file = workspace.Write("outer/inner/input.bin", [1]);
        string outer = workspace.PathFor("outer");
        string inner = workspace.PathFor("outer/inner");
        bool reachedOpen = false;
        WindowsFileLease lease = Assert.IsType<WindowsFileLease>(WindowsFileLease.TryAcquire(file, stage =>
        {
            // The file is not open yet, so only the folder handles can refuse this move.
            if (stage == WindowsStableCustodyStage.BeforeRootOpen)
            {
                reachedOpen = true;
                _ = Assert.Throws<IOException>(() => Directory.Move(inner, inner + ".moved"));
            }
        }));
        Assert.True(reachedOpen);
        using (lease)
        {
            lease.Stream.Dispose();
            _ = Assert.Throws<IOException>(() => TestFiles.WriteAllBytes(file, [9], FileShare.ReadWrite));
            _ = Assert.Throws<IOException>(() => File.Delete(file));
            _ = Assert.Throws<IOException>(() => TestFiles.Move(file, file + ".moved"));
            _ = Assert.Throws<IOException>(() => Directory.Move(inner, inner + ".moved"));
            _ = Assert.Throws<IOException>(() => Directory.Move(outer, outer + ".moved"));
            string sibling = workspace.Write("outer/inner/sibling.bin", [2]);
            File.Delete(sibling);
        }
        lease.Dispose();

        TestFiles.WriteAllBytes(file, [9]);
        TestFiles.Move(file, file + ".moved");
        File.Delete(file + ".moved");
        Directory.Move(inner, inner + ".moved");
        Directory.Move(outer, outer + ".moved");
    }
}
