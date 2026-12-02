// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using System.Text;
using Xunit;

namespace Nvt.Core.TestSupport.Tests;

/// <summary>Pins the stream-based fixture file helpers.</summary>
public sealed class TestFilesTests
{
    /// <summary>Bytes written to a file are the bytes on disk, and a second write replaces them.</summary>
    [Fact]
    public async Task WriteAllBytesCreatesAndReplacesTheFile()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("data.bin");

        TestFiles.WriteAllBytes(path, [1, 2, 3, 4]);
        TestFiles.WriteAllBytes(path, [9]);

        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        Assert.Equal(1, stream.Length);
        Assert.Equal(9, stream.ReadByte());
    }

    /// <summary>Lines come back without terminators, for LF and CRLF alike.</summary>
    [Fact]
    public async Task ReadLinesAsyncSplitsLines()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("lines.txt");
        TestFiles.WriteAllBytes(path, Encoding.UTF8.GetBytes("one\r\ntwo\nthree"));

        string[] lines = await TestFiles.ReadLinesAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(["one", "two", "three"], lines);
    }

    /// <summary>A canceled token stops the read.</summary>
    [Fact]
    public async Task ReadLinesAsyncHonorsCancellation()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("lines.txt");
        TestFiles.WriteAllBytes(path, Encoding.UTF8.GetBytes("one\ntwo\n"));
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        OperationCanceledException? canceled = null;
        try { _ = await TestFiles.ReadLinesAsync(path, cancellation.Token); } catch (OperationCanceledException thrown) { canceled = thrown; }

        Assert.NotNull(canceled);
    }

    /// <summary>Both text readers detect Unicode BOMs and preserve non-ASCII content and line endings.</summary>
    [Theory]
    [InlineData("utf8", false)]
    [InlineData("utf8", true)]
    [InlineData("utf16le", true)]
    [InlineData("utf16be", true)]
    [InlineData("utf32", true)]
    public async Task ReadAllTextDetectsEncodingAsync(string encodingName, bool bom)
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("text.txt");
        const string Text = "fixture \u2713\r\nnext\n";
        Encoding encoding = encodingName switch
        {
            "utf16le" => Encoding.Unicode,
            "utf16be" => Encoding.BigEndianUnicode,
            "utf32" => Encoding.UTF32,
            _ => new UTF8Encoding(bom),
        };
        TestFiles.WriteAllBytes(path, [.. encoding.GetPreamble(), .. encoding.GetBytes(Text)]);

        Assert.Equal(Text, TestFiles.ReadAllText(path));
        Assert.Equal(Text, await TestFiles.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    /// <summary>Malformed UTF-8 uses replacement characters, matching the default file text reader.</summary>
    [Fact]
    public async Task ReadAllTextReplacesInvalidUtf8Async()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("invalid.txt");
        TestFiles.WriteAllBytes(path, [0xC3, 0x28]);

        Assert.Equal("\uFFFD(", TestFiles.ReadAllText(path));
        Assert.Equal("\uFFFD(", await TestFiles.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    /// <summary>A canceled read completes before attempting to open a missing fixture.</summary>
    [Fact]
    public async Task ReadAllTextAsyncCancelsBeforeOpeningAsync()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("missing.txt");
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        OperationCanceledException? canceled = null;
        try { _ = await TestFiles.ReadAllTextAsync(path, cancellation.Token); } catch (OperationCanceledException thrown) { canceled = thrown; }

        Assert.NotNull(canceled);
        Assert.False(File.Exists(path));
    }

    /// <summary>An empty path is rejected.</summary>
    [Fact]
    public void EmptyPathIsRejected()
    {
        _ = Assert.Throws<ArgumentException>(() => TestFiles.WriteAllBytes(" ", []));
        _ = Assert.Throws<ArgumentNullException>(() => TestFiles.WriteAllBytes("x", null!));
    }
}
