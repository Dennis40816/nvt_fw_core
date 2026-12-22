// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.IO;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.IO;

public sealed class AtomicOutputInterleavingTests
{
    [Fact]
    public async Task MissingDestinationStaysAbsentUntilWriterCompletes()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("output.bin");
        var staged = new SignalWait("partial output staged");
        var release = new SignalWait("finish writer");
        Task write = AtomicOutput.WriteAsync(path, async (stream, token) =>
        {
            await stream.WriteAsync("first"u8.ToArray(), token);
            staged.Set();
            await release.WaitAsync(token);
            await stream.WriteAsync("last"u8.ToArray(), token);
        }, TestContext.Current.CancellationToken);

        try
        {
            await staged.WaitAsync(TestContext.Current.CancellationToken);
            Assert.False(File.Exists(path));
        }
        finally
        {
            release.Set();
            await SignalWait.WaitAsync(write, "output publication", cancellationToken: TestContext.Current.CancellationToken);
        }

        Assert.Equal("firstlast"u8.ToArray(), TestFiles.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(workspace.RootPath));
    }

    [Fact]
    public async Task LastCompletedWriterReplacesConcurrentPublication()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("output.bin");
        TestFiles.WriteAllBytes(path, "original"u8.ToArray());
        var staged = new SignalWait("first writer staged");
        var release = new SignalWait("finish first writer");
        Task first = AtomicOutput.WriteAsync(path, async (stream, token) =>
        {
            await stream.WriteAsync("first-"u8.ToArray(), token);
            staged.Set();
            await release.WaitAsync(token);
            await stream.WriteAsync("complete"u8.ToArray(), token);
        }, TestContext.Current.CancellationToken);

        try
        {
            await staged.WaitAsync(TestContext.Current.CancellationToken);
            await AtomicOutput.WriteBytesAsync(path, "second"u8.ToArray(), TestContext.Current.CancellationToken);
            Assert.Equal("second"u8.ToArray(), TestFiles.ReadAllBytes(path));
        }
        finally
        {
            release.Set();
            await SignalWait.WaitAsync(first, "first publication", cancellationToken: TestContext.Current.CancellationToken);
        }

        Assert.Equal("first-complete"u8.ToArray(), TestFiles.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(workspace.RootPath));
    }

    [Fact]
    public async Task FailedWriterPreservesConcurrentPublication()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("output.bin");
        TestFiles.WriteAllBytes(path, "original"u8.ToArray());
        var staged = new SignalWait("failing writer staged");
        var release = new SignalWait("fail writer");
        var failure = new IOException("Synthetic writer failure.");
        Task<Exception?> first = Record.ExceptionAsync(() => AtomicOutput.WriteAsync(path, async (stream, token) =>
        {
            await stream.WriteAsync("partial"u8.ToArray(), token);
            staged.Set();
            await release.WaitAsync(token);
            throw failure;
        }, TestContext.Current.CancellationToken)).AsTask();

        try
        {
            await staged.WaitAsync(TestContext.Current.CancellationToken);
            await AtomicOutput.WriteBytesAsync(path, "second-complete"u8.ToArray(), TestContext.Current.CancellationToken);
        }
        finally
        {
            release.Set();
            await SignalWait.WaitAsync(first, "failed writer cleanup", cancellationToken: TestContext.Current.CancellationToken);
        }

        Assert.Same(failure, await first);
        Assert.Equal("second-complete"u8.ToArray(), TestFiles.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(workspace.RootPath));
    }
}
