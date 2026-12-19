// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.IO;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.IO;

/// <summary>The scope publishes bytes through a sibling temporary file below one verified parent directory.</summary>
public sealed class AtomicFileWriteScopeTests : IDisposable
{
    private static readonly byte[] _newBytes = [1, 2, 3, 4, 5];
    private static readonly byte[] _priorBytes = [9, 9];
    private readonly TestWorkspace _workspace = TestWorkspace.Create();
    private readonly string _directory;

    public AtomicFileWriteScopeTests() => _directory = _workspace.RootPath;

    public void Dispose() => _workspace.Dispose();

    /// <summary>The two-argument write creates a missing destination and leaves no sibling behind after dispose.</summary>
    [Fact]
    public async Task WriteCreatesAMissingDestinationAndLeavesNoSibling()
    {
        string path = Path.Combine(_directory, "doc.json");

        using (var scope = AtomicFileWriteScope.Open(path))
        {
            await scope.WriteAsync(_newBytes, TestContext.Current.CancellationToken);
        }

        Assert.Equal(_newBytes, await ReadBytesAsync(path));
        Assert.Equal(path, Assert.Single(Directory.GetFileSystemEntries(_directory)));
    }

    /// <summary>The two-argument write replaces an existing destination.</summary>
    [Fact]
    public async Task WriteReplacesAnExistingDestination()
    {
        string path = Path.Combine(_directory, "doc.json");
        TestFiles.WriteAllBytes(path, _priorBytes);

        using (var scope = AtomicFileWriteScope.Open(path))
        {
            await scope.WriteAsync(_newBytes, TestContext.Current.CancellationToken);
        }

        Assert.Equal(_newBytes, await ReadBytesAsync(path));
        Assert.Single(Directory.GetFileSystemEntries(_directory));
    }

    /// <summary>An explicit overwrite choice of true replaces an existing destination.</summary>
    [Fact]
    public async Task ExplicitOverwriteReplacesAnExistingDestination()
    {
        string path = Path.Combine(_directory, "doc.json");
        TestFiles.WriteAllBytes(path, _priorBytes);

        using (var scope = AtomicFileWriteScope.Open(path))
        {
            await scope.WriteAsync(_newBytes, overwrite: true, TestContext.Current.CancellationToken);
        }

        Assert.Equal(_newBytes, await ReadBytesAsync(path));
        Assert.Single(Directory.GetFileSystemEntries(_directory));
    }

    /// <summary>A create-only write creates a missing destination.</summary>
    [Fact]
    public async Task CreateOnlyWriteCreatesAMissingDestination()
    {
        string path = Path.Combine(_directory, "doc.json");

        using (var scope = AtomicFileWriteScope.Open(path))
        {
            await scope.WriteAsync(_newBytes, overwrite: false, TestContext.Current.CancellationToken);
        }

        Assert.Equal(_newBytes, await ReadBytesAsync(path));
        Assert.Single(Directory.GetFileSystemEntries(_directory));
    }

    /// <summary>A create-only write fails on an existing destination, keeps its bytes, and removes the temporary file.</summary>
    [Fact]
    public async Task CreateOnlyWriteFailsOnAnExistingDestinationAndKeepsIt()
    {
        string path = Path.Combine(_directory, "doc.json");
        TestFiles.WriteAllBytes(path, _priorBytes);

        using (var scope = AtomicFileWriteScope.Open(path))
        {
            _ = await Assert.ThrowsAnyAsync<IOException>(async () =>
                await scope.WriteAsync(_newBytes, overwrite: false, TestContext.Current.CancellationToken));
        }

        Assert.Equal(_priorBytes, await ReadBytesAsync(path));
        Assert.Equal(path, Assert.Single(Directory.GetFileSystemEntries(_directory)));
    }

    /// <summary>A destination that appears after the flush is not replaced by a create-only write.</summary>
    [Fact]
    public async Task CreateOnlyWriteDoesNotReplaceADestinationThatAppearsBeforePublish()
    {
        string path = Path.Combine(_directory, "doc.json");

        using (IAtomicFileWriteScopePlatform scope = OpenPlatform(path))
        {
            _ = await Assert.ThrowsAnyAsync<IOException>(async () => await scope.WriteAsync(
                _newBytes,
                overwrite: false,
                beforePublish: _ =>
                {
                    TestFiles.WriteAllBytes(path, _priorBytes);
                    return ValueTask.CompletedTask;
                },
                TestContext.Current.CancellationToken));
        }

        Assert.Equal(_priorBytes, await ReadBytesAsync(path));
        Assert.Equal(path, Assert.Single(Directory.GetFileSystemEntries(_directory)));
    }

    /// <summary>An explicit write checks cancellation at the commit boundary and leaves the destination unchanged.</summary>
    [Fact]
    public async Task ExplicitWriteChecksCancellationBeforePublish()
    {
        string path = Path.Combine(_directory, "doc.json");
        TestFiles.WriteAllBytes(path, _priorBytes);
        using var cancellation = new CancellationTokenSource();

        using (IAtomicFileWriteScopePlatform scope = OpenPlatform(path))
        {
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await scope.WriteAsync(
                _newBytes,
                overwrite: true,
                beforePublish: async _ => await cancellation.CancelAsync(),
                cancellation.Token));
        }

        Assert.Equal(_priorBytes, await ReadBytesAsync(path));
        Assert.Equal(path, Assert.Single(Directory.GetFileSystemEntries(_directory)));
    }

    /// <summary>The two-argument write keeps its original promotion: no cancellation check after the flush.</summary>
    [Fact]
    public async Task TwoArgumentWriteDoesNotCheckCancellationBeforePublish()
    {
        string path = Path.Combine(_directory, "doc.json");
        using var cancellation = new CancellationTokenSource();

        using (IAtomicFileWriteScopePlatform scope = OpenPlatform(path))
        {
            await scope.WriteAsync(
                _newBytes,
                overwrite: null,
                beforePublish: async _ => await cancellation.CancelAsync(),
                cancellation.Token);
        }

        Assert.Equal(_newBytes, await ReadBytesAsync(path));
    }

    /// <summary>A token that is already cancelled stops the write before any file is published.</summary>
    [Fact]
    public async Task ACancelledTokenPublishesNothing()
    {
        string path = Path.Combine(_directory, "doc.json");

        using (var scope = AtomicFileWriteScope.Open(path))
        {
            _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await scope.WriteAsync(_newBytes, overwrite: true, new CancellationToken(canceled: true)));
        }

        Assert.False(File.Exists(path));
        Assert.Empty(Directory.GetFileSystemEntries(_directory));
    }

    /// <summary>The temporary file sits beside the destination, and the name keeps the dot, destination name, guid and suffix.</summary>
    [Fact]
    public async Task TheTemporaryFileIsASiblingWithTheDocumentedName()
    {
        string path = Path.Combine(_directory, "doc.json");
        string? temporaryName = null;

        using (IAtomicFileWriteScopePlatform scope = OpenPlatform(path))
        {
            await scope.WriteAsync(
                _newBytes,
                overwrite: true,
                beforePublish: _ =>
                {
                    temporaryName = Directory.GetFiles(_directory, ".doc.json.*.tmp").Select(Path.GetFileName).Single();
                    return ValueTask.CompletedTask;
                },
                TestContext.Current.CancellationToken);
        }

        Assert.NotNull(temporaryName);
        Assert.Matches(@"^\.doc\.json\.[0-9a-f]{32}\.tmp$", temporaryName);
        Assert.False(File.Exists(Path.Combine(_directory, temporaryName)));
    }

    /// <summary>A failure while the file is staged removes the temporary file.</summary>
    [Fact]
    public async Task AFailureBeforePublishRemovesTheTemporaryFile()
    {
        string path = Path.Combine(_directory, "doc.json");

        using (IAtomicFileWriteScopePlatform scope = OpenPlatform(path))
        {
            _ = await Assert.ThrowsAsync<InvalidOperationException>(async () => await scope.WriteAsync(
                _newBytes,
                overwrite: true,
                beforePublish: _ => throw new InvalidOperationException("stop"),
                TestContext.Current.CancellationToken));
        }

        Assert.Empty(Directory.GetFileSystemEntries(_directory));
    }

    /// <summary>The sibling name helper keeps the format and gives each call a new guid.</summary>
    [Fact]
    public void SiblingNamesKeepTheFormatAndDiffer()
    {
        string first = AtomicFileWriteScope.SiblingName("doc.json", AtomicFileWriteScope.LeaseSuffix);
        string second = AtomicFileWriteScope.SiblingName("doc.json", AtomicFileWriteScope.LeaseSuffix);

        Assert.Matches(@"^\.doc\.json\.[0-9a-f]{32}\.lease$", first);
        Assert.NotEqual(first, second);
        Assert.Equal(".tmp", AtomicFileWriteScope.TemporarySuffix);
    }

    /// <summary>The scope never creates the parent directory.</summary>
    [Fact]
    public void OpenFailsWhenTheParentDirectoryIsMissing()
    {
        string path = Path.Combine(_directory, "missing", "doc.json");

        _ = Assert.ThrowsAny<IOException>(() => AtomicFileWriteScope.Open(path));
        Assert.False(Directory.Exists(Path.Combine(_directory, "missing")));
    }

    /// <summary>A blank destination path is refused before any file system call.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void OpenRefusesABlankPath(string path)
    {
        _ = Assert.Throws<ArgumentException>(() => AtomicFileWriteScope.Open(path));
    }

    /// <summary>A null destination path is refused.</summary>
    [Fact]
    public void OpenRefusesANullPath()
    {
        _ = Assert.Throws<ArgumentNullException>(() => AtomicFileWriteScope.Open(null!));
    }

    /// <summary>A parent directory that is a symbolic link is refused.</summary>
    [Fact]
    public void OpenRefusesAParentThatIsASymbolicLink()
    {
        string realDirectory = Path.Combine(_directory, "real");
        string link = Path.Combine(_directory, "link");
        _ = Directory.CreateDirectory(realDirectory);
        Nvt.Core.Tests.Files.TestSymbolicLinks.CreateDirectoryOrSkip(link, realDirectory);

        Exception failure = Assert.ThrowsAny<Exception>(() => AtomicFileWriteScope.Open(Path.Combine(link, "doc.json")));
        Assert.True(failure is IOException or UnauthorizedAccessException);
        if (OperatingSystem.IsWindows())
        {
            Assert.Equal(AtomicFileWriteScope.RedirectedHResult, failure.HResult);
        }

        Assert.Empty(Directory.GetFileSystemEntries(realDirectory));
    }

    /// <summary>An existing plain directory has an exact path.</summary>
    [Fact]
    public void HasExactDirectoryPathAcceptsAPlainDirectory()
    {
        Assert.True(AtomicFileWriteScope.HasExactDirectoryPath(_directory));
        Assert.Empty(Directory.GetFileSystemEntries(_directory));
    }

    /// <summary>A missing directory reports an IO failure, not false.</summary>
    [Fact]
    public void HasExactDirectoryPathFailsForAMissingDirectory()
    {
        _ = Assert.ThrowsAny<IOException>(() => AtomicFileWriteScope.HasExactDirectoryPath(Path.Combine(_directory, "missing")));
    }

    /// <summary>A write after dispose is refused before it touches the directory.</summary>
    [Fact]
    public async Task WriteAfterDisposeIsRefused()
    {
        string path = Path.Combine(_directory, "doc.json");
        var scope = AtomicFileWriteScope.Open(path);
        scope.Dispose();

        _ = await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            await scope.WriteAsync(_newBytes, TestContext.Current.CancellationToken));
        _ = await Assert.ThrowsAsync<ObjectDisposedException>(async () =>
            await scope.WriteAsync(_newBytes, overwrite: true, TestContext.Current.CancellationToken));
        scope.Dispose();
        Assert.False(File.Exists(path));
    }

    /// <summary>A directory path that goes through a symbolic link has no exact path.</summary>
    [Fact]
    public void HasExactDirectoryPathRejectsASymbolicLink()
    {
        string realDirectory = Path.Combine(_directory, "real");
        string link = Path.Combine(_directory, "link");
        _ = Directory.CreateDirectory(realDirectory);
        Nvt.Core.Tests.Files.TestSymbolicLinks.CreateDirectoryOrSkip(link, realDirectory);

        Assert.False(AtomicFileWriteScope.HasExactDirectoryPath(link));
    }

    /// <summary>The open scope shows one lease file beside the destination and removes it when disposed.</summary>
    [Fact]
    public void TheLeaseFileExistsWhileTheScopeIsOpen()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Only the Windows scope holds a lease file.");
        }

        string path = Path.Combine(_directory, "doc.json");

        using (AtomicFileWriteScope.Open(path))
        {
            string lease = Assert.Single(Directory.GetFiles(_directory));
            Assert.Matches(@"^\.doc\.json\.[0-9a-f]{32}\.lease$", Path.GetFileName(lease));
            _ = Assert.ThrowsAny<Exception>(() => File.Delete(lease));
        }

        Assert.Empty(Directory.GetFileSystemEntries(_directory));
    }

    /// <summary>The Windows scope refuses to move its directory while it is open.</summary>
    [Fact]
    public void TheWindowsScopePinsItsDirectoryUntilDisposed()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Directory pinning by an open handle is a Windows behavior.");
        }

        string nested = Path.Combine(_directory, "nested", "rules");
        string moved = Path.Combine(_directory, "nested", "rules-moved");
        _ = Directory.CreateDirectory(nested);

        using (AtomicFileWriteScope.Open(Path.Combine(nested, "rule.json")))
        {
            _ = Assert.Throws<IOException>(() => Directory.Move(nested, moved));
        }

        Directory.Move(nested, moved);
        Directory.Move(moved, nested);
    }

    private static IAtomicFileWriteScopePlatform OpenPlatform(string path) => OperatingSystem.IsWindows()
        ? WindowsAtomicFileWriteScope.Open(path)
        : UnixAtomicFileWriteScope.Open(path);

    private static async Task<byte[]> ReadBytesAsync(string path)
    {
        await using var input = File.OpenRead(path);
        using var buffer = new MemoryStream();
        await input.CopyToAsync(buffer, TestContext.Current.CancellationToken);
        return buffer.ToArray();
    }
}
