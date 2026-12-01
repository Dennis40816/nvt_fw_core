// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Avalonia.LogConsole;
using Nvt.Core.LogConsole;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.LogConsole;

public sealed class ConsoleCopyTextTests
{
    [Theory]
    [InlineData(0, 65_535, 65_535)]
    [InlineData(1, 65_535, 65_535)]
    [InlineData(2, 65_535, 65_535)]
    [InlineData(0, 65_534, 65_536)]
    [InlineData(1, 65_534, 65_536)]
    [InlineData(2, 65_534, 65_536)]
    [InlineData(0, 1023, 65_536)]
    [InlineData(1, 1023, 65_536)]
    [InlineData(2, 1023, 65_536)]
    public void CopyLimitPreservesSurrogatePairs(int path, int pairStart, int expectedLength)
    {
        var prefix = path == 2 ? "[app] " : string.Empty;
        var value = new string('a', pairStart - prefix.Length) + "\ud83d\ude00" + new string('b', ConsoleCopyText.MaximumCharacters);
        using var content = new InMemoryLogTextContent(value);
        var row = new ConsoleRow(new(1), LogLevel.Info, path == 0 ? value : "app", content, 0, null,
            [1], default, default, 1, [], string.Empty);

        var copied = path switch
        {
            0 => ConsoleCopyText.Source(row),
            1 => ConsoleCopyText.Message(row),
            _ => ConsoleCopyText.Rows([row, row], new() { IncludeTime = false, IncludeLevel = false }),
        };

        Assert.Equal((prefix + value)[..expectedLength], copied);
    }
}
