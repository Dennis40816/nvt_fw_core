// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;
using Nvt.Core.LogConsole;
using Xunit;

namespace Nvt.Core.Tests.LogConsole;

public sealed class ConsoleRowSelectionTests
{
    [Theory]
    [InlineData(0, 0, new long[] { 2 })]
    [InlineData(1, 0, new long[] { 1, 2, 9 })]
    [InlineData(2, 0, new long[] { 1, 9 })]
    [InlineData(3, 0, new long[] { 1, 2, 9 })]
    [InlineData(5, 0, new long[] { 1, 9 })]
    [InlineData(5, 1, new long[] { 2, 9 })]
    [InlineData(5, 2, new long[] { 1, 2, 4, 5, 9 })]
    public void SelectionActionsPreserveRawIdentities(int action, int rowIndex, long[] expected)
    {
        using var content = new InMemoryLogTextContent("message");
        var rows = Rows(content);
        var selection = ImmutableHashSet.Create(1L, 2L, 9L);
        var result = ConsoleRowSelection.Select(rows, rows[rowIndex], selection, 1, (ConsoleSelectionAction)action,
            static _ => throw new InvalidOperationException());
        Assert.Equal(expected, result.Selection.Order());
        Assert.Equal(1, result.Anchor);
        if (action == 3) Assert.Same(selection, result.Selection);
    }

    [Theory]
    [InlineData(2, 2, new long[] { 1, 2, 3, 4, 5 }, 2)]
    [InlineData(0, 5, new long[] { 1, 2, 3, 4, 5 }, 5)]
    [InlineData(1, 99, new long[] { 1, 3 }, 1)]
    public void RangeIsInclusiveInEitherDirectionAndResetsAnEvictedAnchor(int rowIndex, long anchor,
        long[] expected, long expectedAnchor)
    {
        using var content = new InMemoryLogTextContent("message");
        var rows = Rows(content);
        var result = ConsoleRowSelection.Select(rows, rows[rowIndex], [9], anchor, ConsoleSelectionAction.Range,
            entry => ConsoleRowSelection.FindEntry(rows, entry));
        Assert.Equal(expected, result.Selection.Order());
        Assert.Equal(expectedAnchor, result.Anchor);
    }

    [Fact]
    public void RangeResetsAnchorWhenLookupCannotFindItInTheCurrentProjection()
    {
        using var content = new InMemoryLogTextContent("message");
        var rows = Rows(content);
        var result = ConsoleRowSelection.Select(rows, rows[1], [9], 2, ConsoleSelectionAction.Range, static _ => -1);
        Assert.Equal(new long[] { 1, 3 }, result.Selection.Order());
        Assert.Equal(1, result.Anchor);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(3, true)]
    [InlineData(2, false)]
    [InlineData(9, false)]
    public void GroupMembershipUsesAnyRetainedMember(long selected, bool expected)
    {
        using var content = new InMemoryLogTextContent("message");
        var row = Rows(content)[1];
        var state = new ConsoleViewState { Selection = [selected] };
        Assert.Equal(expected, ConsoleRowSelection.Contains(row, state));
        Assert.Equal(expected, ConsoleRowSelection.Contains(row, state.Selection));
    }

    [Theory]
    [InlineData(false, null, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, false)]
    public void ExpansionPreservesOtherRowsAndToggleTakesPrecedence(bool toggle, bool? requested, bool expected)
    {
        var first = new ConsoleRowId(1);
        var other = new ConsoleRowId(9);
        ImmutableHashSet<ConsoleRowId> expanded = [first, other];
        var result = ConsoleRowSelection.Expand(expanded, first, toggle, requested);
        Assert.Equal(expected, result.Contains(first));
        Assert.Contains(other, result);
        if (!toggle && requested is null) Assert.Same(expanded, result);
        Assert.Contains(first, ConsoleRowSelection.Expand([], first, true, null));
    }

    private static ImmutableArray<ConsoleRow> Rows(ILogTextContent content)
        => [Row(2, [2], content), Row(1, [1, 3], content), Row(4, [4, 5], content)];

    private static ConsoleRow Row(long id, ImmutableArray<long> members, ILogTextContent content)
        => new(new(id), LogLevel.Info, "app", content, 0, null, members,
            default, default, members.Length, [], string.Empty);
}
