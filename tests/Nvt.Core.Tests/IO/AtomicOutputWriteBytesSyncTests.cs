// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.IO;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.IO;

/// <summary>Verifies the synchronous byte write against the guarantees of the asynchronous one.</summary>
public sealed class AtomicOutputWriteBytesSyncTests : IDisposable
{
    private static readonly byte[] _priorBytes = [0x21, 0x43, 0x65];
    private readonly TestWorkspace _workspace = TestWorkspace.Create();

    /// <summary>Verifies the exact bytes, the missing parent folders and that no temporary file remains.</summary>
    /// <param name="length">The payload length.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData((64 * 1024) + 1)]
    [InlineData(1024 * 1024)]
    public void WritesTheExactBytesBelowMissingParents(int length)
    {
        var path = _workspace.GetPath("nested/child/state.bin");
        var bytes = Enumerable.Range(0, length).Select(index => (byte)(index % 251)).ToArray();

        AtomicOutput.WriteBytes(path, bytes);

        Assert.Equal(bytes, TestFiles.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(Path.GetDirectoryName(path)!));
    }

    /// <summary>Verifies that an existing destination is replaced and an abandoned temporary file is left alone.</summary>
    [Fact]
    public void ReplacesTheDestinationAndKeepsAnAbandonedTemporaryFile()
    {
        var path = _workspace.GetPath("state.bin");
        var abandoned = _workspace.GetPath(".state.bin.00112233445566778899aabbccddeeff.tmp");
        TestFiles.WriteAllBytes(path, _priorBytes);
        TestFiles.WriteAllBytes(abandoned, _priorBytes);

        AtomicOutput.WriteBytes(path, [1, 2]);

        Assert.Equal([1, 2], TestFiles.ReadAllBytes(path));
        Assert.Equal(_priorBytes, TestFiles.ReadAllBytes(abandoned));
        Assert.Equal(2, Directory.GetFiles(_workspace.RootPath).Length);
    }

    /// <summary>Verifies that a blank path fails exactly as it does for the asynchronous write.</summary>
    /// <param name="path">The rejected path.</param>
    /// <returns>The test operation.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task RejectsABlankPathAsTheAsynchronousWriteDoes(string? path)
    {
        var expected = await Assert.ThrowsAnyAsync<ArgumentException>(
            () => AtomicOutput.WriteBytesAsync(path!, ReadOnlyMemory<byte>.Empty, TestContext.Current.CancellationToken));

        var actual = Record.Exception(() => AtomicOutput.WriteBytes(path!, []));

        Assert.IsType(expected.GetType(), actual);
        Assert.Equal(expected.Message, actual.Message);
    }

    /// <summary>Verifies the error for a path without a parent folder.</summary>
    [Fact]
    public void RejectsARootPath()
    {
        var root = Path.GetPathRoot(_workspace.RootPath)!;

        var error = Assert.Throws<InvalidOperationException>(() => AtomicOutput.WriteBytes(root, []));

        Assert.Equal("Output path has no parent directory.", error.Message);
    }

    /// <summary>Verifies that a failed disk flush keeps the destination and removes the temporary file.</summary>
    [Fact]
    public void AFlushFailureKeepsTheDestinationAndRemovesTheTemporaryFile()
    {
        var path = _workspace.GetPath("state.bin");
        TestFiles.WriteAllBytes(path, _priorBytes);
        var failure = new IOException("Synthetic flush failure.");

        var error = Record.Exception(() => AtomicOutput.WriteBytes(path, [1], temporary => new FailingFlushStream(temporary, failure, false)));

        Assert.Same(failure, error);
        Assert.Equal(_priorBytes, TestFiles.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(_workspace.RootPath));
    }

    /// <summary>Verifies that a failed cleanup does not replace the original error.</summary>
    [Fact]
    public void ACleanupFailureKeepsTheOriginalError()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows refuses to delete a read-only file.");
        var path = _workspace.GetPath("state.bin");
        TestFiles.WriteAllBytes(path, _priorBytes);
        var failure = new IOException("Synthetic flush failure.");

        var error = Record.Exception(() => AtomicOutput.WriteBytes(path, [1], temporary => new FailingFlushStream(temporary, failure, true)));

        var temporary = Assert.Single(Directory.GetFiles(_workspace.RootPath, "*.tmp"));
        File.SetAttributes(temporary, FileAttributes.Normal);
        Assert.Same(failure, error);
        Assert.Equal(_priorBytes, TestFiles.ReadAllBytes(path));
    }

    /// <summary>Verifies that a read-only destination is refused, kept, and leaves no temporary file.</summary>
    [Fact]
    public void AReadOnlyDestinationIsKept()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows refuses to replace a read-only file.");
        var path = _workspace.GetPath("state.bin");
        TestFiles.WriteAllBytes(path, _priorBytes);
        File.SetAttributes(path, FileAttributes.ReadOnly);

        var error = Record.Exception(() => AtomicOutput.WriteBytes(path, [1]));

        File.SetAttributes(path, FileAttributes.Normal);
        Assert.IsType<UnauthorizedAccessException>(error);
        Assert.Equal(_priorBytes, TestFiles.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(_workspace.RootPath));
    }

    /// <inheritdoc />
    public void Dispose() => _workspace.Dispose();

    private sealed class FailingFlushStream(string path, IOException failure, bool blockCleanup)
        : FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)
    {
        public override void Flush(bool flushToDisk)
        {
            if (!flushToDisk)
            {
                base.Flush(flushToDisk);
                return;
            }

            if (blockCleanup)
            {
                File.SetAttributes(Name, FileAttributes.ReadOnly);
            }

            throw failure;
        }
    }
}
