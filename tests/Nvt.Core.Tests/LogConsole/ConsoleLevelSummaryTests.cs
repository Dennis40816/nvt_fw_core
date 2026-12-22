// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using Nvt.Core.LogConsole;
using Xunit;

namespace Nvt.Core.Tests.LogConsole;

public sealed class ConsoleLevelSummaryTests
{
    [Theory]
    [InlineData(63, 0, 0, 6)]
    [InlineData(0, 1, 0, 0)]
    [InlineData(62, 2, 1, 5)]
    [InlineData(60, 2, 2, 4)]
    [InlineData(32, 3, 5, 1)]
    [InlineData(61, 4, 0, 5)]
    [InlineData(4, 4, 2, 1)]
    [InlineData(16, 4, 4, 1)]
    public void SummaryClassifiesCompleteEmptyThresholdAndCustomSets(int mask, int kind, int floor, int enabled)
    {
        var summary = ConsoleLevelSummary.Describe(Filter(mask));
        Assert.Equal(kind, (int)summary.Kind);
        Assert.Equal((LogLevel)floor, summary.Floor);
        Assert.Equal(enabled, summary.Enabled);
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(16, 1)]
    [InlineData(32, 2)]
    [InlineData(48, 0)]
    public void HiddenErrorsCountRawErrorsAndFatalsDespiteSearchAndDedupe(int mask, int expected)
    {
        using var store = LogStoreTests.CreateStore();
        store.Add(LogLevel.Info, "app", "info");
        store.Add(LogLevel.Error, "app", "error");
        store.Add(LogLevel.Error, "app", "error");
        store.Add(LogLevel.Fatal, "app", "fatal");
        store.Add(LogLevel.Fatal, "other", "excluded");
        using var snapshot = LogStoreTests.Capture(store);
        var filter = Filter(mask) with { SelectedSources = ["app"], SearchText = "missing", Deduplicate = true };
        using var projection = ConsoleProjector.Project(snapshot, filter, new ConsoleViewState());
        Assert.Empty(projection.Rows);
        Assert.Equal(expected, ConsoleLevelSummary.HiddenErrors(filter, projection));
    }

    private static ConsoleFilter Filter(int mask)
        => new() { EnabledLevels = Enum.GetValues<LogLevel>().Where(level => (mask & (1 << (int)level)) != 0).ToImmutableHashSet() };
}
