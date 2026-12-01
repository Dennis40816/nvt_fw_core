// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Persistence;
using Nvt.Core.Launcher.Repository;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Persistence;

/// <summary>Pins both state-file entry points and their shared content-change classification.</summary>
public sealed class BoundedStateFileTests
{
    /// <summary>Only nonempty files at or below the bound return their exact bytes.</summary>
    [Theory]
    [InlineData(false, 0, false)]
    [InlineData(false, 1, true)]
    [InlineData(false, 3, true)]
    [InlineData(false, 4, true)]
    [InlineData(false, 5, false)]
    [InlineData(true, 0, false)]
    [InlineData(true, 1, true)]
    [InlineData(true, 3, true)]
    [InlineData(true, 4, true)]
    [InlineData(true, 5, false)]
    public async Task LengthBoundariesPreserveExactBytes(bool repository, int length, bool admitted)
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("state.bin");
        byte[] bytes = Enumerable.Range(1, length).Select(value => (byte)value).ToArray();
        TestFiles.WriteAllBytes(path, bytes);

        Assert.Equal(admitted ? bytes : null, await ReadAsync(repository, path, 4, TestContext.Current.CancellationToken));
        using var released = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Equal(length, released.Length);
    }

    /// <summary>Absent files are ignored before observing an already cancelled token.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingFileReturnsNullBeforeCancellation(bool repository)
    {
        using var workspace = TestWorkspace.Create();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        Assert.Null(await ReadAsync(repository, workspace.GetPath("absent.bin"), 4, cancellation.Token));
    }

    /// <summary>Argument errors retain the platform messages, exception types, and original parameter names.</summary>
    [Theory]
    [InlineData(false, null)]
    [InlineData(false, "")]
    [InlineData(false, " \t")]
    [InlineData(true, null)]
    [InlineData(true, "")]
    [InlineData(true, " \t")]
    public async Task InvalidPathPreservesArgumentContract(bool repository, string? path)
    {
        ArgumentException expected = Assert.ThrowsAny<ArgumentException>(() => ArgumentException.ThrowIfNullOrWhiteSpace(path));
        ArgumentException actual = await Assert.ThrowsAnyAsync<ArgumentException>(() =>
            ReadAsync(repository, path!, 4, TestContext.Current.CancellationToken).AsTask());

        Assert.Equal(expected.GetType(), actual.GetType());
        Assert.Equal("path", actual.ParamName);
        Assert.Equal(expected.Message, actual.Message);
    }

    /// <summary>The byte-bound check precedes filesystem access and preserves its argument contract.</summary>
    [Theory]
    [InlineData(false, 0)]
    [InlineData(false, -1)]
    [InlineData(true, 0)]
    [InlineData(true, -1)]
    public async Task InvalidBoundPreservesArgumentContract(bool repository, int maximumBytes)
    {
        var expected = Assert.Throws<ArgumentOutOfRangeException>(() => ArgumentOutOfRangeException.ThrowIfLessThan(maximumBytes, 1));
        var actual = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            ReadAsync(repository, "absent.bin", maximumBytes, TestContext.Current.CancellationToken).AsTask());

        Assert.Equal("maximumBytes", actual.ParamName);
        Assert.Equal(maximumBytes, actual.ActualValue);
        Assert.Equal(expected.Message, actual.Message);
    }

    /// <summary>Cancellation on admitted content propagates and releases the file.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelledReadReleasesFile(bool repository)
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("state.bin");
        TestFiles.WriteAllBytes(path, [1, 2, 3, 4]);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ReadAsync(repository, path, 4, cancellation.Token).AsTask());

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        using var released = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Equal(4, released.Length);
    }

    /// <summary>Linked files are ignored before opening content or observing cancellation.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReparseFileReturnsNullBeforeCancellation(bool repository)
    {
        using var workspace = TestWorkspace.Create();
        string target = workspace.GetPath("target.bin");
        string link = workspace.GetPath("link.bin");
        TestFiles.WriteAllBytes(target, [1, 2, 3, 4]);
        try
        {
            File.CreateSymbolicLink(link, target);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            Assert.Skip($"Symbolic link creation is unsupported: {exception.GetType().Name}.");
        }
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        Assert.Null(await ReadAsync(repository, link, 4, cancellation.Token));
    }

    /// <summary>Premature EOF keeps the state-reader exception rather than the lower-level change exception.</summary>
    [Fact]
    public async Task ShortReadPreservesEndOfStreamMessage()
    {
        using var stream = new MemoryStream([1, 2, 3]);
        var exception = await Assert.ThrowsAsync<EndOfStreamException>(() =>
            BoundedStateFile.ReadContentAsync(stream, 4, TestContext.Current.CancellationToken).AsTask());

        Assert.Equal("Unable to read beyond the end of the stream.", exception.Message);
        Assert.True(stream.CanRead);
    }

    /// <summary>One byte beyond the admitted length rejects growing content.</summary>
    [Fact]
    public async Task GrowingContentReturnsNull()
    {
        using var stream = new MemoryStream([1, 2, 3, 4, 5, 6]);

        Assert.Null(await BoundedStateFile.ReadContentAsync(stream, 4, TestContext.Current.CancellationToken));
        Assert.Equal(5, stream.Position);
        Assert.True(stream.CanRead);
    }

    private static ValueTask<byte[]?> ReadAsync(bool repository, string path, int maximumBytes, CancellationToken token) =>
        repository ? RepositoryPathSafety.ReadBoundedFileAsync(path, maximumBytes, token)
            : BoundedStateFile.ReadAsync(path, maximumBytes, token);
}
