// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Layout;
using Xunit;

namespace Nvt.Core.Tests.Layout;

public sealed class WrapLayoutPlanTests
{
    [Fact]
    public void PlanPositionsCannotBeMutatedThroughACollectionInterface()
    {
        WrapLayoutPlan plan = BalancedWrapLayout.Calculate([(20, 10)], 100, 5, 7, true);
        var positions = Assert.IsAssignableFrom<IList<(double X, double Y)>>(plan.Positions);

        Assert.True(positions.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => positions[0] = (10, 20));
        Assert.Equal((0d, 0d), Assert.Single(plan.Positions));
    }
}
