// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using System.Text;
using Nvt.Core.LogConsole;
using Xunit;

namespace Nvt.Core.Tests.LogConsole;

public sealed class ConsoleRowTextTests
{
    public static IEnumerable<object[]> ExportCases() =>
        from prefix in new (bool Time, bool Level, string Text)[]
        {
            (false, false, "[來源] "), (false, true, "[Warn] [來源] "),
            (true, false, "13:14:15.123 [來源] "), (true, true, "13:14:15.123 [Warn] [來源] "),
        }
        from mode in Enum.GetValues<ConsoleTimeMode>()
        select new object[] { prefix.Time, prefix.Level, mode, prefix.Text };

    [Theory]
    [MemberData(nameof(ExportCases))]
    public async Task ExportAndCopyShareExactPrefixNewlinesAndRepeatSuffix(
        bool includeTime, bool includeLevel, ConsoleTimeMode mode, string prefix)
    {
        using var store = LogStoreTests.CreateStore();
        var timestamp = new DateTimeOffset(new DateTime(2026, 1, 2, 13, 14, 15, 123, DateTimeKind.Local));
        const string message = "first\r\nsecond \U0001F600";
        store.Add(LogLevel.Warn, "來源", message, timestamp);
        store.Add(LogLevel.Warn, "來源", message, timestamp);
        using var snapshot = LogStoreTests.Capture(store);
        var options = new ConsoleExportOptions(includeTime, includeLevel);
        string expected = prefix + "first\r\nsecond \U0001F600 ×2";
        using var projection = ConsoleProjector.Project(snapshot, new ConsoleFilter { Deduplicate = true, TimeMode = mode },
            new ConsoleViewState(), new ConsoleProjectionOptions
            {
                Culture = CultureInfo.GetCultureInfo("fr-FR"),
                AbsoluteTimeZone = TimeZoneInfo.Utc,
                RelativeTimeTemplate = "{0} secondes",
            });
        Assert.Equal(expected, ConsoleExportFormatter.FormatVisible(projection, options));
        Assert.Equal(expected, ConsoleCopyText.Rows(projection.Rows, options));
        Assert.Equal(expected, ConsoleExportFormatter.FormatSelection(projection, [1], options));
        using var stream = new MemoryStream();
        await ConsoleExportFormatter.WriteLogAsync(stream, projection, options, TestContext.Current.CancellationToken);
        Assert.Equal(Encoding.UTF8.GetBytes(expected), stream.ToArray());
    }

    [Fact]
    public void CopyCapsLargeSourcePrefixWhileExportKeepsCompleteText()
    {
        var source = new string('s', ConsoleCopyText.MaximumCharacters - 2) + "\U0001F600";
        using var content = new InMemoryLogTextContent("message");
        var row = new ConsoleRow(new(1), LogLevel.Info, source, content, 0, null, [1], default, default, 1, [], string.Empty);
        Assert.Equal("[" + source[..^2], ConsoleCopyText.Rows([row], new(false, false)));
        Assert.Equal("[" + source + "] ", string.Concat(ConsoleExportFormatter.Prefix(row, new(false, false))));
    }
}
