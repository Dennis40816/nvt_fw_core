// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.IO;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Tests.IO;

public sealed class TextExportWriterBoundaryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EmptyTextReplacesExistingContent(bool includeBom)
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("export.txt");
        TestFiles.WriteAllBytes(path, "long prior content"u8.ToArray());
        byte[] expected = includeBom ? [0xef, 0xbb, 0xbf] : [];

        await TextExportWriter.WriteAsync(path, string.Empty, includeBom, TestContext.Current.CancellationToken);

        Assert.Equal(expected, TestFiles.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(workspace.RootPath));
    }

    [Fact]
    public async Task MixedNewlinesAndUnicodeAreWrittenWithoutConversion()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("export.txt");
        byte[] expected = [0x41, 0x0d, 0x0a, 0xe4, 0xb8, 0xad, 0x0a, 0xf0, 0x9f, 0x9a, 0x80, 0x0d, 0x5a];

        await TextExportWriter.WriteAsync(path, "A\r\n中\n🚀\rZ", includeBom: false, TestContext.Current.CancellationToken);

        Assert.Equal(expected, TestFiles.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(workspace.RootPath));
    }
}
