// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;
using Nvt.Core.Inputs;
using Xunit;

namespace Nvt.Core.Tests.Inputs;

/// <summary>Pins invariant parsing, normalization, clamping and display without a UI session.</summary>
public sealed class DecimalInputRulesTests
{
    [Theory]
    [InlineData("12.3456", "12.3456")]
    [InlineData("+12.5", "12.5")]
    [InlineData("-12.5", "-12.5")]
    [InlineData(".5", "0.5")]
    [InlineData("1.", "1")]
    [InlineData("1.25e+2", "125")]
    [InlineData("-2E-2", "-0.02")]
    [InlineData(" \t+3.50\r\n", "3.5")]
    public void ParsingAcceptsInvariantFloatSyntax(string text, string expected)
    {
        var success = DecimalInputRules.TryParseText(text, 1m, false,
            decimal.MinValue, decimal.MaxValue, out var value);

        Assert.True(success);
        Assert.Equal(Parse(expected), value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("oops")]
    [InlineData("1,234")]
    [InlineData("1,5")]
    [InlineData("1 234")]
    [InlineData("1.234,5")]
    [InlineData("12-")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("1e29")]
    [InlineData("79228162514264337593543950336")]
    [InlineData("-79228162514264337593543950336")]
    public void InvalidTextReturnsFalse(string? text)
    {
        var success = DecimalInputRules.TryParseText(text, 1m, true, -10m, 10m, out var value);

        Assert.False(success);
        Assert.Equal(0m, value);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    [InlineData("zh-TW")]
    public void ParsingAndFormattingIgnoreCurrentCulture(string culture)
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

            Assert.True(DecimalInputRules.TryParseText(" \t+1.25e+1\r\n", 1m, false,
                decimal.MinValue, decimal.MaxValue, out var value));
            Assert.Equal(12.5m, value);
            Assert.Equal("12.50", DecimalInputRules.Format(value, "0.00"));
            Assert.False(DecimalInputRules.TryParseText("1,5", 1m, false,
                decimal.MinValue, decimal.MaxValue, out _));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    /// <summary>Formatting retains custom formats, whitespace fallback and invariant separators.</summary>
    [Theory]
    [InlineData("0.###", "12.346")]
    [InlineData("0.00", "12.35")]
    [InlineData("+0.0;-0.0;0", "+12.3")]
    [InlineData("0.00E+00", "1.23E+01")]
    [InlineData("", "12.3456")]
    [InlineData("  ", "12.3456")]
    public void FormattingKeepsLiteralDisplay(string format, string expectedDisplay)
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var value = DecimalInputRules.Clamp(12.3456m, decimal.MinValue, decimal.MaxValue);

            Assert.Equal(12.3456m, value);
            Assert.Equal(expectedDisplay, DecimalInputRules.Format(value, format));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Theory]
    [InlineData("1.24", "0.5", "-10", "10", "1", "1")]
    [InlineData("1.25", "0.5", "-10", "10", "1.5", "1.5")]
    [InlineData("-1.24", "0.5", "-10", "10", "-1", "-1")]
    [InlineData("-1.25", "0.5", "-10", "10", "-1.5", "-1.5")]
    [InlineData("0.25", "0.5", "-10", "10", "0.5", "0.5")]
    [InlineData("-0.25", "0.5", "-10", "10", "-0.5", "-0.5")]
    [InlineData("1.26", "0.5", "-1.3", "1.3", "1.3", "1.3")]
    [InlineData("-1.26", "0.5", "-1.3", "1.3", "-1.3", "-1.3")]
    [InlineData("999", "1", "-2", "3", "3", "3")]
    [InlineData("-999", "1", "-2", "3", "-2", "-2")]
    [InlineData("1.25", "0", "-10", "10", "1.25", "1.25")]
    [InlineData("1.25", "-1", "-10", "10", "1.25", "1.25")]
    [InlineData("79228162514264337593543950335", "1", "-79228162514264337593543950335", "79228162514264337593543950335", "79228162514264337593543950335", "79228162514264337593543950335")]
    [InlineData("-79228162514264337593543950335", "1", "-79228162514264337593543950335", "79228162514264337593543950335", "-79228162514264337593543950335", "-79228162514264337593543950335")]
    public void SnapAndClampKeepLiteralBoundaries(string text, string step, string minimum,
        string maximum, string expectedValue, string expectedDisplay)
    {
        var success = DecimalInputRules.TryParseText(text, Parse(step), true,
            Parse(minimum), Parse(maximum), out var value);

        Assert.True(success);
        Assert.Equal(Parse(expectedValue), value);
        Assert.Equal(expectedDisplay, DecimalInputRules.Format(value, "0.###"));
    }

    [Theory]
    [InlineData("1.24", "1.24")]
    [InlineData("9", "1.3")]
    [InlineData("-9", "-1.3")]
    public void DisabledSnappingStillClamps(string text, string expected)
    {
        Assert.True(DecimalInputRules.TryParseText(text, 0.5m, false, -1.3m, 1.3m, out var value));
        Assert.Equal(Parse(expected), value);
    }

    [Theory]
    [InlineData("1.24", "1.24")]
    [InlineData("-79228162514264337593543950335", "-2")]
    [InlineData("79228162514264337593543950335", "3")]
    public void ClampDoesNotSnap(string text, string expected)
    {
        Assert.Equal(Parse(expected), DecimalInputRules.Clamp(Parse(text), -2m, 3m));
    }

    [Theory]
    [InlineData("0", "2")]
    [InlineData("2", "-2")]
    [InlineData("3", "-2")]
    public void ClampChecksLowerBoundFirstEvenForReversedBounds(string text, string expected)
    {
        Assert.Equal(Parse(expected), DecimalInputRules.Clamp(Parse(text), 2m, -2m));
    }

    [Theory]
    [InlineData("79228162514264337593543950335", false)]
    [InlineData("-79228162514264337593543950335", false)]
    [InlineData("79228162514264337593543950335", true)]
    [InlineData("-79228162514264337593543950335", true)]
    public void DecimalEndpointsRoundtripWithoutSaturation(string text, bool snap)
    {
        Assert.True(DecimalInputRules.TryParseText(text, 1m, snap,
            decimal.MinValue, decimal.MaxValue, out var value));
        Assert.Equal(Parse(text), value);
        Assert.Equal(text, DecimalInputRules.Format(value, "0.###"));
    }

    [Theory]
    [InlineData("79228162514264337593543950335", "0.1")]
    [InlineData("-79228162514264337593543950335", "0.1")]
    [InlineData("79228162514264337593543950335", "10")]
    [InlineData("-79228162514264337593543950335", "10")]
    public void NormalizationOverflowIsPreservedBeforeFiniteClamping(string text, string step)
    {
        Assert.Throws<OverflowException>(() =>
            DecimalInputRules.TryParseText(text, Parse(step), true, -10m, 10m, out _));
    }

    [Fact]
    public void NullFormatUsesInvariantDefault()
    {
        Assert.Equal("12.3456", DecimalInputRules.Format(12.3456m, null));
    }

    [Fact]
    public void InvalidFormatExceptionIsPreserved()
    {
        Assert.Throws<FormatException>(() => DecimalInputRules.Format(12m, "Q"));
    }

    private static decimal Parse(string text) => decimal.Parse(text, CultureInfo.InvariantCulture);
}
