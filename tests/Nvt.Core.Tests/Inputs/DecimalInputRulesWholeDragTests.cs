// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using Nvt.Core.Inputs;
using Xunit;

namespace Nvt.Core.Tests.Inputs;

/// <summary>Pins NFH whole-step drag rounding without duplicating the step calculation.</summary>
public sealed class DecimalInputRulesWholeDragTests
{
    [Theory]
    [InlineData(false, false, 3d, "1.49")]
    [InlineData(false, true, 2.94d, "1.24")]
    [InlineData(false, true, 3d, "1.74")]
    [InlineData(false, true, -3d, "0.74")]
    [InlineData(true, false, 3d, "1.74")]
    [InlineData(true, true, 3d, "1.74")]
    [InlineData(false, true, 12d, "2.24")]
    [InlineData(false, true, -12d, "0.24")]
    [InlineData(false, true, 0d, "1.24")]
    public void DragRoundsTheCountFromTheUnsnappedOrigin(bool snap, bool whole, double pixels, string expected)
    {
        Assert.Equal((decimal?)decimal.Parse(expected, CultureInfo.InvariantCulture),
            DecimalInputRules.ApplyDrag(1.24m, pixels, 6d, 0.5m, snap, whole, -10m, 10m));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void WholeStepsStillDisableNonpositiveSteps(int step)
    {
        Assert.Null(DecimalInputRules.ApplyDrag(4m, 12d, 6d, step, false, true, -1m, 3m));
    }

    [Fact]
    public void WholeStepsKeepClampingPixelMinimumAndOverflow()
    {
        Assert.Equal((decimal?)3m, DecimalInputRules.ApplyDrag(4m, 0d, 6d, 1m, false, true, -1m, 3m));
        Assert.Equal((decimal?)5m, DecimalInputRules.ApplyDrag(4m, 0.5d, 0d, 1m, false, true, -10m, 10m));
        Assert.Throws<OverflowException>(() =>
            DecimalInputRules.ApplyDrag(decimal.MaxValue, 6d, 6d, 1m, false, true, -10m, 10m));
        Assert.Throws<OverflowException>(() =>
            DecimalInputRules.ApplyDrag(0m, double.MaxValue, 6d, 0m, false, true, -10m, 10m));
    }
}
