// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.History;
using Xunit;

namespace Nvt.Core.Tests.History;

public sealed class HistoryLayoutTests
{
    [Fact]
    public void LinearHistoryUsesOneLane()
    {
        var rows = HistoryLayout.Create([new("c", "b"), new("b", "a"), new("a")]);

        Assert.Collection(rows,
            row => AssertRow(row, 0, false, true, [], []),
            row => AssertRow(row, 0, true, true, [], []),
            row => AssertRow(row, 0, true, false, [], []));
    }

    [Fact]
    public void TwoBranchesJoinAtTheirParent()
    {
        var rows = HistoryLayout.Create([new("a", "root"), new("b", "root"), new("root")]);

        Assert.Collection(rows,
            row => AssertRow(row, 0, false, true, [], []),
            row => AssertRow(row, 1, false, true, [0], []),
            row => AssertRow(row, 0, true, false, [], [1]));
    }

    [Fact]
    public void NestedBranchKeepsPassingLanesUntilTheirParent()
    {
        var rows = HistoryLayout.Create([new("a", "inner"), new("b", "root"), new("c", "inner"), new("inner", "root"), new("root")]);

        Assert.Collection(rows,
            row => AssertRow(row, 0, false, true, [], []),
            row => AssertRow(row, 1, false, true, [0], []),
            row => AssertRow(row, 2, false, true, [0, 1], []),
            row => AssertRow(row, 0, true, true, [1], [2]),
            row => AssertRow(row, 0, true, false, [], [1]));
    }

    [Fact]
    public void MissingParentContinuesThroughTheLastRow()
    {
        var rows = HistoryLayout.Create([new("a", "missing"), new("root")]);

        Assert.Collection(rows,
            row => AssertRow(row, 0, false, true, [], []),
            row => AssertRow(row, 1, false, false, [0], []));
    }

    [Fact]
    public void EachCutOffParentKeepsItsOwnLane()
    {
        var rows = HistoryLayout.Create([new("a", "first"), new("b", "second"), new("c")]);

        Assert.Collection(rows,
            row => AssertRow(row, 0, false, true, [], []),
            row => AssertRow(row, 1, false, true, [0], []),
            row => AssertRow(row, 2, false, false, [0, 1], []));
    }

    [Fact]
    public void SeparateRootsReuseTheFreedLane()
    {
        var rows = HistoryLayout.Create([new("a", "first"), new("first"), new("b", "second"), new("second")]);

        Assert.Collection(rows,
            row => AssertRow(row, 0, false, true, [], []),
            row => AssertRow(row, 0, true, false, [], []),
            row => AssertRow(row, 0, false, true, [], []),
            row => AssertRow(row, 0, true, false, [], []));
    }

    [Fact]
    public void SingleRecordHasNoConnections() =>
        AssertRow(Assert.Single(HistoryLayout.Create([new("a")])), 0, false, false, [], []);

    [Fact]
    public void EmptyHistoryHasNoRows() => Assert.Empty(HistoryLayout.Create([]));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void EmptyIdentifierIsRejected(string id) =>
        Assert.Throws<ArgumentException>(() => HistoryLayout.Create([new(id)]));

    [Fact]
    public void DuplicateIdentifierIsRejected() =>
        Assert.Throws<ArgumentException>(() => HistoryLayout.Create([new("a"), new("a")]));

    [Fact]
    public void SelfParentIsRejected() =>
        Assert.Throws<ArgumentException>(() => HistoryLayout.Create([new("a", "a")]));

    [Fact]
    public void NewerParentIsRejected() =>
        Assert.Throws<ArgumentException>(() => HistoryLayout.Create([new("a"), new("b", "a")]));

    [Fact]
    public void EmptyParentIdentifierIsRejected() =>
        Assert.Throws<ArgumentException>(() => HistoryLayout.Create([new("a", "")]));

    [Fact]
    public void LayoutOwnsItsResult()
    {
        HistoryNode[] nodes = [new("a", "b"), new("b")];
        var rows = HistoryLayout.Create(nodes);
        nodes[0] = new("different");

        Assert.True(rows[0].Down);
        Assert.Throws<NotSupportedException>(() => ((IList<HistoryRowLayout>)rows).Clear());
        Assert.Throws<NotSupportedException>(() => ((IList<int>)rows[0].PassingLanes).Add(9));
    }

    private static void AssertRow(HistoryRowLayout row, int lane, bool up, bool down, int[] passing, int[] joining)
    {
        Assert.Equal(lane, row.Lane);
        Assert.Equal(up, row.Up);
        Assert.Equal(down, row.Down);
        Assert.Equal(passing, row.PassingLanes);
        Assert.Equal(joining, row.JoiningLanes);
    }
}
