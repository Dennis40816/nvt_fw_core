// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;
using Nvt.Core.IO;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.IO;

public sealed class TextExportWriterTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReplacesExistingTargetWithExactUtf8Bytes(bool includeBom)
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("export.txt");
        TestFiles.WriteAllText(path, "Previous longer content to replace completely.");
        const string Text = "Export 測試 € 🚀\r\n";
        byte[] content = Encoding.UTF8.GetBytes(Text);
        byte[] expected = includeBom ? [.. Encoding.UTF8.GetPreamble(), .. content] : content;

        await TextExportWriter.WriteAsync(path, Text, includeBom, TestContext.Current.CancellationToken);

        Assert.Equal(expected, TestFiles.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(workspace.RootPath));
    }

    [Fact]
    public async Task MissingFolderFailsWithoutCreatingAnything()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("missing/export.txt");

        var error = await Assert.ThrowsAsync<DirectoryNotFoundException>(() =>
            TextExportWriter.WriteAsync(path, "text", false, TestContext.Current.CancellationToken));

        Assert.Contains(path, error.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFileSystemEntries(workspace.RootPath));
    }

    [Fact]
    public async Task AccessFailureNamesOnlyTheTarget()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("export.txt");
        var failure = new UnauthorizedAccessException("private-stage.tmp");

        var error = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => TextExportWriter.WriteAsync(
            path, "text", false, (_, _, _) => Task.FromException(failure), TestContext.Current.CancellationToken));

        Assert.Equal($"Access to the path '{path}' is denied.", error.Message);
        Assert.Same(failure, error.InnerException);
    }

    [Fact]
    public async Task IoFailureKeepsTheReasonAndAddsTheTarget()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("export.txt");
        var failure = new IOException("The disk is full.");

        var error = await Assert.ThrowsAsync<IOException>(() => TextExportWriter.WriteAsync(
            path, "text", false, (_, _, _) => Task.FromException(failure), TestContext.Current.CancellationToken));

        Assert.Equal($"The disk is full. (export target '{path}')", error.Message);
        Assert.Same(failure, error.InnerException);
    }

    [Fact]
    public async Task DirectoryTargetFailureKeepsDirectoryAndNamesTarget()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("export.txt");
        Directory.CreateDirectory(path);
        Exception? error = await Record.ExceptionAsync(() =>
            TextExportWriter.WriteAsync(path, "text", false, TestContext.Current.CancellationToken));
        Assert.True(error is IOException or UnauthorizedAccessException);
        Assert.Contains(path, error.Message, StringComparison.Ordinal);
        Assert.True(Directory.Exists(path));
        Assert.Empty(Directory.GetFiles(workspace.RootPath));
    }

    [Fact]
    public async Task CancellationPreservesPriorTargetAndCleansStagingFile()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("export.txt");
        TestFiles.WriteAllText(path, "original");
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            TextExportWriter.WriteAsync(path, "replacement", false, cancellation.Token));

        Assert.Equal("original"u8.ToArray(), TestFiles.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(workspace.RootPath));
    }
}
