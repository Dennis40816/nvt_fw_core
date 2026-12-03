// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using System.Text;
using Nvt.Core.LogConsole;
using Xunit;

namespace Nvt.Core.Tests.LogConsole;

public sealed class ConsoleRowTextTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ExportAndCopyShareExactPrefixNewlinesAndRepeatSuffix(bool includeTime, bool includeLevel)
    {
        using var store = LogStoreTests.CreateStore();
        var timestamp = new DateTimeOffset(2026, 1, 2, 13, 14, 15, 123, TimeSpan.FromHours(8));
        const string message = "first\r\nsecond \U0001F600";
        store.Add(LogLevel.Warn, "來源", message, timestamp);
        store.Add(LogLevel.Warn, "來源", message, timestamp);
        using var snapshot = LogStoreTests.Capture(store);
        var options = new ConsoleExportOptions(includeTime, includeLevel);
        var expected = (includeTime ? TimeZoneInfo.ConvertTime(timestamp, TimeZoneInfo.Local)
            .ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " : string.Empty)
            + (includeLevel ? "[Warn] " : string.Empty) + "[來源] " + message + " ×2";
        foreach (var mode in Enum.GetValues<ConsoleTimeMode>())
        {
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
