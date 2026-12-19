// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Layout;
using Xunit;

namespace Nvt.Core.Tests.Layout;

public sealed class WrapBoundaryTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(15)]
    [InlineData(100)]
    public void SingleItemKeepsItsSizeRegardlessOfAvailableWidth(double availableWidth)
    {
        var sizes = new (double Width, double Height)[] { (30, 20) };

        WrapLayoutPlan plan = BalancedWrapLayout.Calculate(sizes, availableWidth, 5, 7, true);

        Assert.Equal(30, plan.Width);
        Assert.Equal(20, plan.Height);
        Assert.Equal((0d, 0d), Assert.Single(plan.Positions));
    }

    [Theory]
    [InlineData(65, 65, 20, 35, 0)]
    [InlineData(64, 30, 37, 0, 17)]
    public void WrappingIncludesSpacingAndAllowsAnExactFit(
        double availableWidth, double width, double height, double secondX, double secondY)
    {
        var sizes = new (double Width, double Height)[] { (30, 10), (30, 20) };

        WrapLayoutPlan plan = BalancedWrapLayout.Calculate(sizes, availableWidth, 5, 7, false);

        Assert.Equal(width, plan.Width);
        Assert.Equal(height, plan.Height);
        Assert.Equal([(0d, 0d), (secondX, secondY)], plan.Positions);
    }

    [Fact]
    public void BalancingAllowsAnExactFitAndRecalculatesThePreviousRowHeight()
    {
        var sizes = new (double Width, double Height)[] { (20, 10), (25, 30), (30, 15) };

        WrapLayoutPlan plan = BalancedWrapLayout.Calculate(sizes, 60, 5, 7, true);

        Assert.Equal(60, plan.Width);
        Assert.Equal(47, plan.Height);
        Assert.Equal([(0d, 0d), (0d, 17d), (30d, 17d)], plan.Positions);
    }
}
