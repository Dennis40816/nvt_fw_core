// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.IO;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.IO;

public sealed class AtomicFileWriteScopeReuseTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ScopeCanReplaceItsPriorPublicationWithEmptyContent(bool explicitOverwrite)
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("state.bin");

        using (var scope = AtomicFileWriteScope.Open(path))
        {
            await scope.WriteAsync("longer prior content"u8.ToArray(), TestContext.Current.CancellationToken);
            await (explicitOverwrite
                ? scope.WriteAsync(ReadOnlyMemory<byte>.Empty, overwrite: true, TestContext.Current.CancellationToken)
                : scope.WriteAsync(ReadOnlyMemory<byte>.Empty, TestContext.Current.CancellationToken));
        }

        Assert.Empty(TestFiles.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(workspace.RootPath));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CanceledWritePreservesExistingDestination(bool? overwrite)
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("state.bin");
        TestFiles.WriteAllBytes(path, "original"u8.ToArray());
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        using (var scope = AtomicFileWriteScope.Open(path))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await (overwrite.HasValue
                ? scope.WriteAsync("replacement"u8.ToArray(), overwrite.Value, cancellation.Token)
                : scope.WriteAsync("replacement"u8.ToArray(), cancellation.Token)));
        }

        Assert.Equal("original"u8.ToArray(), TestFiles.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(workspace.RootPath));
    }

    [Fact]
    public async Task CreateOnlyConflictLeavesScopeUsableForReplacement()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("state.bin");
        TestFiles.WriteAllBytes(path, "original"u8.ToArray());

        using (var scope = AtomicFileWriteScope.Open(path))
        {
            await Assert.ThrowsAnyAsync<IOException>(async () =>
                await scope.WriteAsync("rejected"u8.ToArray(), overwrite: false, TestContext.Current.CancellationToken));
            await scope.WriteAsync("accepted"u8.ToArray(), overwrite: true, TestContext.Current.CancellationToken);
        }

        Assert.Equal("accepted"u8.ToArray(), TestFiles.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(workspace.RootPath));
    }
}
