// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using Nvt.Core.Inputs;
using Xunit;

namespace Nvt.Core.Tests.Inputs;

/// <summary>Pins step and drag arithmetic, including no-op and overflow differences.</summary>
public sealed class DecimalInputRulesSteppingTests
{
    [Theory]
    [InlineData("1", true, "4.5")]
    [InlineData("-1", true, "3.5")]
    [InlineData("2", true, "5")]
    [InlineData("-2", true, "3")]
    [InlineData("0.5", true, "4.5")]
    [InlineData("-0.5", true, "3.5")]
    [InlineData("0.5", false, "4.25")]
    [InlineData("-0.5", false, "3.75")]
    public void StepsKeepFrozenRounding(string steps, bool snap, string expected)
    {
        var value = DecimalInputRules.ApplySteps(4m, Parse(steps), 0.5m, snap, -10m, 10m);

        Assert.Equal((decimal?)Parse(expected), value);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.49")]
    [InlineData("-0.49")]
    public void ZeroRoundedDeltaDoesNotPublishEvenWhenStartNeedsClamping(string steps)
    {
        Assert.Null(DecimalInputRules.ApplySteps(4m, Parse(steps), 0.5m, true, -1m, 3m));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void NonpositiveStepDisablesStepsAndDrag(string step)
    {
        Assert.Null(DecimalInputRules.ApplySteps(4m, 1m, Parse(step), true, -1m, 3m));
        Assert.Null(DecimalInputRules.ApplyDrag(4m, 12d, 6d, Parse(step), true, -1m, 3m));
    }

    [Theory]
    [InlineData("8", "3")]
    [InlineData("-10", "-1")]
    public void StepsClampAfterArithmetic(string steps, string expected)
    {
        Assert.Equal((decimal?)Parse(expected),
            DecimalInputRules.ApplySteps(2m, Parse(steps), 1m, true, -1m, 3m));
    }

    [Fact]
    public void StepsRoundTheCountWithoutSnappingTheStartValue()
    {
        Assert.Equal((decimal?)1.74m, DecimalInputRules.ApplySteps(1.24m, 1m, 0.5m, true, -10m, 10m));
        Assert.Equal((decimal?)1.74m, DecimalInputRules.ApplyDrag(1.24m, 6d, 6d, 0.5m, true, -10m, 10m));
    }

    [Theory]
    [InlineData(6d, 2.94d, true, "4")]
    [InlineData(6d, 3d, true, "4.5")]
    [InlineData(6d, -3d, true, "3.5")]
    [InlineData(6d, 12d, true, "5")]
    [InlineData(6d, -12d, true, "3")]
    [InlineData(6d, 3d, false, "4.25")]
    [InlineData(12d, 6d, true, "4.5")]
    [InlineData(0d, 0.5d, true, "4.5")]
    [InlineData(-6d, 1d, true, "4.5")]
    public void DragKeepsFrozenPixelSteps(double pixelsPerStep, double verticalPixels,
        bool snap, string expected)
    {
        var value = DecimalInputRules.ApplyDrag(4m, verticalPixels, pixelsPerStep, 0.5m, snap, -10m, 10m);

        Assert.Equal((decimal?)Parse(expected), value);
    }

    [Theory]
    [InlineData(0d)]
    [InlineData(2.94d)]
    [InlineData(-2.94d)]
    public void ZeroRoundedDragDeltaReturnsTheClampedStartValue(double pixels)
    {
        Assert.Equal((decimal?)3m, DecimalInputRules.ApplyDrag(4m, pixels, 6d, 0.5m, true, -1m, 3m));
    }

    [Fact]
    public void DragRecomputesFromTheSameStartValueAfterReachingABound()
    {
        Assert.Equal((decimal?)6m, DecimalInputRules.ApplyDrag(4m, 60d, 6d, 1m, true, 0m, 6m));
        Assert.Equal((decimal?)5m, DecimalInputRules.ApplyDrag(4m, 6d, 6d, 1m, true, 0m, 6m));
        Assert.Equal((decimal?)4m, DecimalInputRules.ApplyDrag(4m, 0d, 6d, 1m, true, 0m, 6m));
    }

    [Fact]
    public void DecimalUnderflowKeepsTheZeroDeltaPublicationDifference()
    {
        var step = Parse("0.0000000000000000000000000001");

        Assert.Null(DecimalInputRules.ApplySteps(4m, 0.1m, step, false, -10m, 10m));
        Assert.Equal((decimal?)4m, DecimalInputRules.ApplyDrag(4m, 0.6d, 6d, step, false, -10m, 10m));
    }

    [Theory]
    [InlineData("79228162514264337593543950335", "1", 6d)]
    [InlineData("-79228162514264337593543950335", "-1", -6d)]
    public void StepAndDragAdditionOverflowBeforeFiniteClamping(string start, string steps, double pixels)
    {
        Assert.Throws<OverflowException>(() =>
            DecimalInputRules.ApplySteps(Parse(start), Parse(steps), 1m, true, -10m, 10m));
        Assert.Throws<OverflowException>(() =>
            DecimalInputRules.ApplyDrag(Parse(start), pixels, 6d, 1m, true, -10m, 10m));
    }

    [Theory]
    [InlineData("2", 12d)]
    [InlineData("-2", -12d)]
    public void StepAndDragMultiplicationOverflowBeforeFiniteClamping(string steps, double pixels)
    {
        Assert.Throws<OverflowException>(() =>
            DecimalInputRules.ApplySteps(0m, Parse(steps), decimal.MaxValue, true, -10m, 10m));
        Assert.Throws<OverflowException>(() =>
            DecimalInputRules.ApplyDrag(0m, pixels, 6d, decimal.MaxValue, true, -10m, 10m));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(double.MaxValue)]
    public void DragConversionOverflowPrecedesTheNonpositiveStepCheck(double pixels)
    {
        Assert.Throws<OverflowException>(() =>
            DecimalInputRules.ApplyDrag(4m, pixels, 6d, 0m, true, -10m, 10m));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.Epsilon)]
    public void InvalidOrTinyPixelScalePreservesConversionOverflow(double pixelsPerStep)
    {
        Assert.Throws<OverflowException>(() =>
            DecimalInputRules.ApplyDrag(4m, double.MaxValue, pixelsPerStep, 1m, true, -10m, 10m));
    }

    private static decimal Parse(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);
}
