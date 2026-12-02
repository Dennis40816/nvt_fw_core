// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Layout;
using Xunit;

namespace Nvt.Core.Tests.Layout;

/// <summary>Pins literal positions and sizes from the frozen wrapping and balancing algorithm.</summary>
public sealed class BalancedWrapLayoutTests
{
    [Fact]
    public void OneRowKeepsChildSizesAndHorizontalSpacing()
    {
        var plan = BalancedWrapLayout.Calculate([(20, 10), (30, 20), (10, 15)], 100, 5, 7, true);

        Assert.Equal(70, plan.Width);
        Assert.Equal(20, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((25d, 0d), position),
            position => Assert.Equal((60d, 0d), position));
    }

    [Fact]
    public void SeveralRowsUseTheirOwnMaximumHeights()
    {
        var plan = BalancedWrapLayout.Calculate(
            [(30, 10), (30, 20), (30, 15), (30, 25), (30, 12), (30, 18)], 65, 5, 7, true);

        Assert.Equal(65, plan.Width);
        Assert.Equal(77, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((35d, 0d), position),
            position => Assert.Equal((0d, 27d), position),
            position => Assert.Equal((35d, 27d), position),
            position => Assert.Equal((0d, 59d), position),
            position => Assert.Equal((35d, 59d), position));
    }

    [Fact]
    public void BalancedLastRowMovesPreviousLastChildAndRecalculatesHeight()
    {
        var plan = BalancedWrapLayout.Calculate([(20, 10), (20, 12), (20, 30), (20, 15)], 70, 5, 7, true);

        Assert.Equal(45, plan.Width);
        Assert.Equal(49, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((25d, 0d), position),
            position => Assert.Equal((0d, 19d), position),
            position => Assert.Equal((25d, 19d), position));
    }

    [Fact]
    public void DisabledBalancingKeepsUnbalancedLastRow()
    {
        var plan = BalancedWrapLayout.Calculate([(20, 10), (20, 12), (20, 30), (20, 15)], 70, 5, 7, false);

        Assert.Equal(70, plan.Width);
        Assert.Equal(52, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((25d, 0d), position),
            position => Assert.Equal((50d, 0d), position),
            position => Assert.Equal((0d, 37d), position));
    }

    [Fact]
    public void BalancingLeavesEarlierRowsUnchanged()
    {
        var plan = BalancedWrapLayout.Calculate(
            [(20, 10), (20, 10), (20, 10), (20, 10), (20, 10), (20, 10), (20, 10)], 70, 5, 7, true);

        Assert.Equal(70, plan.Width);
        Assert.Equal(44, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((25d, 0d), position),
            position => Assert.Equal((50d, 0d), position),
            position => Assert.Equal((0d, 17d), position),
            position => Assert.Equal((25d, 17d), position),
            position => Assert.Equal((0d, 34d), position),
            position => Assert.Equal((25d, 34d), position));
    }

    [Fact]
    public void BalancingDoesNotMoveAChildThatCannotFit()
    {
        var plan = BalancedWrapLayout.Calculate([(20, 10), (30, 20), (60, 15)], 60, 5, 7, true);

        Assert.Equal(60, plan.Width);
        Assert.Equal(42, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((25d, 0d), position),
            position => Assert.Equal((0d, 27d), position));
    }

    [Fact]
    public void BalancingKeepsSingleChildPreviousRow()
    {
        var plan = BalancedWrapLayout.Calculate([(40, 10), (40, 20)], 50, 5, 3, true);

        Assert.Equal(40, plan.Width);
        Assert.Equal(33, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((0d, 13d), position));
    }

    [Fact]
    public void ZeroSizeItemsConsumeSpacing()
    {
        var plan = BalancedWrapLayout.Calculate([(20, 10), (0, 0), (30, 15)], 100, 5, 7, true);

        Assert.Equal(60, plan.Width);
        Assert.Equal(15, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((25d, 0d), position),
            position => Assert.Equal((30d, 0d), position));
    }

    [Fact]
    public void EmptyInputHasZeroSizeEvenWithNonFiniteSpacing()
    {
        var plan = BalancedWrapLayout.Calculate([], 100, double.NaN, double.PositiveInfinity, true);

        Assert.Equal(0, plan.Width);
        Assert.Equal(0, plan.Height);
        Assert.Empty(plan.Positions);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void NonFiniteAvailableWidthKeepsOneRow(double availableWidth)
    {
        var plan = BalancedWrapLayout.Calculate(
            [(20, 10), (30, 20), (40, 5), (10, 15)], availableWidth, 5, 7, true);

        Assert.Equal(115, plan.Width);
        Assert.Equal(20, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((25d, 0d), position),
            position => Assert.Equal((60d, 0d), position),
            position => Assert.Equal((105d, 0d), position));
    }

    [Theory]
    [InlineData(-100)]
    [InlineData(0)]
    public void NonPositiveFiniteWidthWrapsWithoutClampingItemSizes(double availableWidth)
    {
        var plan = BalancedWrapLayout.Calculate([(20, 10), (30, 20)], availableWidth, 5, 7, true);

        Assert.Equal(30, plan.Width);
        Assert.Equal(37, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((0d, 17d), position));
    }

    [Fact]
    public void ZeroSizeItemsCanWrapOnSpacingAlone()
    {
        var plan = BalancedWrapLayout.Calculate([(0, 0), (0, 0)], 0, 5, 7, true);

        Assert.Equal(0, plan.Width);
        Assert.Equal(7, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((0d, 7d), position));
    }

    [Fact]
    public void NegativeSpacingIsNotNormalized()
    {
        var plan = BalancedWrapLayout.Calculate([(20, 10), (20, 12), (20, 15)], 35, -5, -3, false);

        Assert.Equal(35, plan.Width);
        Assert.Equal(24, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((15d, 0d), position),
            position => Assert.Equal((0d, 9d), position));
    }

    [Fact]
    public void WidthAndWrapComparisonKeepTheirDifferentAdditionOrders()
    {
        var plan = BalancedWrapLayout.Calculate(
            [(10000000000000000d, 1), (1, 1)], 10000000000000000d, 1, 0, true);

        Assert.Equal(10000000000000002d, plan.Width);
        Assert.Equal(1, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((10000000000000000d, 0d), position));
    }

    [Fact]
    public void TotalHeightUsesSumThenSpacingWhilePositionsAccumulatePerRow()
    {
        var plan = BalancedWrapLayout.Calculate(
            [(1, 10000000000000000d), (1, 1), (1, 1)], 1, 0, 1, true);

        Assert.Equal(1, plan.Width);
        Assert.Equal(10000000000000002d, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((0d, 10000000000000000d), position),
            position => Assert.Equal((0d, 10000000000000002d), position));
    }

    [Fact]
    public void NaNItemSpacingPreventsWidthComparisonsFromWrapping()
    {
        var plan = BalancedWrapLayout.Calculate([(20, 10), (30, 20)], 0, double.NaN, 7, true);

        Assert.True(double.IsNaN(plan.Width));
        Assert.Equal(20, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((double.NaN, 0d), position));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void NonFiniteLineSpacingAffectsTotalHeightEvenForOneRow(double lineSpacing)
    {
        var plan = BalancedWrapLayout.Calculate([(20, 10)], 100, 5, lineSpacing, true);

        Assert.Equal(20, plan.Width);
        Assert.True(double.IsNaN(plan.Height));
        Assert.Equal((0d, 0d), Assert.Single(plan.Positions));
    }

    [Fact]
    public void PlanDoesNotRetainMutableInput()
    {
        var sizes = new (double Width, double Height)[] { (20, 10), (30, 20) };
        var plan = BalancedWrapLayout.Calculate(sizes, 100, 5, 7, true);

        sizes[0] = (100, 100);

        Assert.Equal(55, plan.Width);
        Assert.Equal(20, plan.Height);
        Assert.Collection(plan.Positions,
            position => Assert.Equal((0d, 0d), position),
            position => Assert.Equal((25d, 0d), position));
    }

    [Fact]
    public void PlanPositionsCannotBeMutatedThroughACollectionInterface()
    {
        var plan = BalancedWrapLayout.Calculate([(20, 10)], 100, 5, 7, true);
        var positions = Assert.IsAssignableFrom<IList<(double X, double Y)>>(plan.Positions);

        Assert.True(positions.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => positions[0] = (10, 20));
        Assert.Equal((0d, 0d), Assert.Single(plan.Positions));
    }
}
