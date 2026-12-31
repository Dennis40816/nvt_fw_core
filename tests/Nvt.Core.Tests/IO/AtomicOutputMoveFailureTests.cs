// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.IO;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.IO;

public sealed class AtomicOutputMoveFailureTests
{
    [Fact]
    public async Task CrossVolumePublicationFailurePreservesSourceAndDirectoryContent()
    {
        using var workspace = TestWorkspace.Create();
        string source = workspace.GetPath("draft.bin");
        string target = workspace.GetPath("out/occupied");
        Directory.CreateDirectory(target);
        string sentinel = Path.Combine(target, "keep.bin");
        TestFiles.WriteAllBytes(source, "source-content"u8.ToArray());
        TestFiles.WriteAllBytes(sentinel, "keep-content"u8.ToArray());

        Exception? error = await Record.ExceptionAsync(() =>
            AtomicOutput.RenameOrCopyAsync(source, target, AtomicOutputMoveTests.CrossDeviceRename, TestContext.Current.CancellationToken));

        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Equal("source-content"u8.ToArray(), TestFiles.ReadAllBytes(source));
        Assert.Equal("keep-content"u8.ToArray(), TestFiles.ReadAllBytes(sentinel));
        Assert.Equal([source], Directory.GetFiles(workspace.RootPath));
        Assert.Empty(Directory.GetFiles(workspace.GetPath("out")));
        Assert.Equal([sentinel], Directory.GetFiles(target));
    }
}
