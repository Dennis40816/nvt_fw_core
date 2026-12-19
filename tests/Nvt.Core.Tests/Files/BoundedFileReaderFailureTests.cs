// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Files;
using Nvt.Core.TestSupport;
using Xunit;
using SharedTestWorkspace = Nvt.Core.TestSupport.TestWorkspace;

namespace Nvt.Core.Tests.Files;

/// <summary>Exercises read failures, cancellation at EOF, and borrowed stream ownership.</summary>
public sealed class BoundedFileReaderFailureTests
{
    /// <summary>An I/O error after accepted content is propagated without publishing a partial result.</summary>
    [Theory]
    [InlineData(FileCaptureMode.IdentityOnly)]
    [InlineData(FileCaptureMode.CaptureBytes)]
    public async Task ReadAndHashAsyncPropagatesIoFailureAfterPartialRead(FileCaptureMode mode)
    {
        var failure = new IOException("Synthetic read failure.");
        await using var stream = new GeneratedReadStream(65537);
        stream.AfterRead = (source, _) => source.AfterRead = (_, _) => throw failure;

        IOException actual = await Assert.ThrowsAsync<IOException>(() =>
            BoundedFileReader.ReadAndHashAsync(stream, 65537, mode,
                TestContext.Current.CancellationToken).AsTask());

        Assert.Same(failure, actual);
    }

    /// <summary>Cancellation signaled by the trailing EOF read prevents a successful empty result.</summary>
    [Theory]
    [InlineData(FileCaptureMode.IdentityOnly)]
    [InlineData(FileCaptureMode.CaptureBytes)]
    public async Task ReadAndHashAsyncHonorsCancellationAtEof(FileCaptureMode mode)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await using var stream = new GeneratedReadStream(0);
        stream.AfterRead = (_, _) => cancellation.Cancel();

        OperationCanceledException exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            BoundedFileReader.ReadAndHashAsync(stream, 0, mode, cancellation.Token).AsTask());

        Assert.Equal(cancellation.Token, exception.CancellationToken);
    }

    /// <summary>The caller can reuse its stream after a successful read.</summary>
    [Theory]
    [InlineData(FileCaptureMode.IdentityOnly)]
    [InlineData(FileCaptureMode.CaptureBytes)]
    public async Task ReadAndHashAsyncLeavesSuccessfulStreamOpen(FileCaptureMode mode)
    {
        await using var stream = new MemoryStream([1, 2, 3]);

        _ = await BoundedFileReader.ReadAndHashAsync(stream, 3, mode,
            TestContext.Current.CancellationToken);

        stream.Position = 0;
        Assert.Equal(1, stream.ReadByte());
    }

    /// <summary>A content-change rejection leaves the borrowed stream available to the caller.</summary>
    [Theory]
    [InlineData(FileCaptureMode.IdentityOnly)]
    [InlineData(FileCaptureMode.CaptureBytes)]
    public async Task ReadAndHashAsyncLeavesRejectedStreamOpen(FileCaptureMode mode)
    {
        await using var stream = new MemoryStream([1, 2, 3]);

        _ = await Assert.ThrowsAsync<FileChangedDuringReadException>(() =>
            BoundedFileReader.ReadAndHashAsync(stream, 4, mode,
                TestContext.Current.CancellationToken).AsTask());

        stream.Position = 0;
        Assert.Equal(1, stream.ReadByte());
    }

    /// <summary>Cancellation does not transfer ownership of the supplied stream.</summary>
    [Theory]
    [InlineData(FileCaptureMode.IdentityOnly)]
    [InlineData(FileCaptureMode.CaptureBytes)]
    public async Task ReadAndHashAsyncLeavesCanceledStreamOpen(FileCaptureMode mode)
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();
        await using var stream = new MemoryStream([1, 2, 3]);

        _ = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            BoundedFileReader.ReadAndHashAsync(stream, 3, mode, cancellation.Token).AsTask());

        Assert.Equal(1, stream.ReadByte());
    }

    /// <summary>Both modes report sharing failure when an existing file is held exclusively.</summary>
    [Theory]
    [InlineData(FileCaptureMode.IdentityOnly)]
    [InlineData(FileCaptureMode.CaptureBytes)]
    public async Task ReadFileAsyncRejectsExclusiveLock(FileCaptureMode mode)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows enforces file sharing.");
        using var workspace = SharedTestWorkspace.Create();
        string path = workspace.GetPath("locked.bin");
        TestFiles.WriteAllBytes(path, [1, 2, 3]);
        await using var blocker = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        _ = await Assert.ThrowsAsync<IOException>(() =>
            BoundedFileReader.ReadFileAsync(path, null, 3, mode,
                TestContext.Current.CancellationToken).AsTask());
    }
}
