// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Theming;
using Xunit;

namespace Nvt.Core.Tests.Theming;

/// <summary>WCAG ratios and the lightness-only contrast guard.</summary>
public sealed class ColorContrastTests
{
    private static readonly uint[] _colors =
    [
        0xFF000000, 0xFFFFFFFF, 0xFF808080, 0xFFFF0000, 0xFF00FF00, 0xFF0000FF,
        0xFF00FFFF, 0xFFFF00FF, 0xFFFFFF00, 0xFF111827, 0xFFF1F5F9, 0xFF1557E9,
    ];

    /// <summary>Known pairs have their WCAG ratios in either order.</summary>
    [Theory]
    [InlineData(0xFF000000u, 0xFFFFFFFFu, 21)]
    [InlineData(0xFF1557E9u, 0xFF1557E9u, 1)]
    [InlineData(0xFF777777u, 0xFFFFFFFFu, 4.478089)]
    [InlineData(0xFFFF0000u, 0xFFFFFFFFu, 3.998477)]
    [InlineData(0x000000FFu, 0xFF000000u, 2.444)]
    public void RatioMatchesWcag(uint first, uint second, double expected)
    {
        Assert.Equal(expected, ColorContrast.Ratio(first, second), 1e-5);
        Assert.Equal(expected, ColorContrast.Ratio(second, first), 1e-5);
    }

    /// <summary>A foreground that already meets the ratio is returned unchanged.</summary>
    [Theory]
    [InlineData(0xFF000000u, 0xFFFFFFFFu, 21)]
    [InlineData(0x80475569u, 0xFFFFFFFFu, 4.5)]
    [InlineData(0xFF1557E9u, 0xFF1557E9u, 1)]
    public void PassingForegroundIsUnchanged(uint foreground, uint background, double minimum)
        => Assert.Equal(foreground, ColorContrast.EnsureRatio(foreground, background, minimum));

    /// <summary>Over all fixed pairs the guard meets a reachable ratio, and otherwise returns the better end.</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(4.5)]
    [InlineData(7)]
    [InlineData(21)]
    public void GuardMeetsTheRatioOrReturnsTheBetterEnd(double minimum)
    {
        foreach (uint background in _colors)
        {
            double black = ColorContrast.Ratio(0xFF000000, background);
            double white = ColorContrast.Ratio(0xFFFFFFFF, background);
            foreach (uint foreground in _colors)
            {
                uint result = ColorContrast.EnsureRatio(foreground, background, minimum);

                if (Math.Max(black, white) >= minimum)
                {
                    Assert.True(ColorContrast.Ratio(result, background) >= minimum, $"{foreground:X8} on {background:X8}");
                }
                else if (ColorContrast.Ratio(foreground, background) < minimum)
                {
                    Assert.Equal(black >= white ? 0xFF000000 : 0xFFFFFFFF, result);
                }
            }
        }
    }

    /// <summary>The adjusted color keeps alpha and hue and stops close to the wanted ratio.</summary>
    [Theory]
    [InlineData(0x805FA5FAu, 0xFFFFFFFFu, true)]
    [InlineData(0xFF1148BEu, 0xFF111827u, false)]
    [InlineData(0xFFE5B35Du, 0xFFFFFBEBu, true)]
    public void GuardChangesOnlyLightness(uint foreground, uint background, bool darker)
    {
        uint result = ColorContrast.EnsureRatio(foreground, background, 4.5);
        Oklch before = Oklch.FromArgb(foreground);
        Oklch after = Oklch.FromArgb(result);

        Assert.Equal(foreground >> 24, result >> 24);
        Assert.Equal(darker, after.Lightness < before.Lightness);
        Assert.Equal(Math.Cos(before.Hue), Math.Cos(after.Hue), 0.03);
        Assert.Equal(Math.Sin(before.Hue), Math.Sin(after.Hue), 0.03);
        Assert.InRange(ColorContrast.Ratio(result, background), 4.5, 4.6);
    }

    /// <summary>When both directions reach the ratio, the smaller lightness change wins.</summary>
    [Theory]
    [InlineData(0xFF6A6A6Au, false)]
    [InlineData(0xFF868686u, true)]
    public void GuardPrefersTheNearerSide(uint foreground, bool lighter)
    {
        const uint Background = 0xFF777777;

        uint result = ColorContrast.EnsureRatio(foreground, Background, 1.5);

        Assert.Equal(lighter, ColorContrast.RelativeLuminance(result) > ColorContrast.RelativeLuminance(Background));
    }

    /// <summary>Ratios outside the WCAG scale are rejected.</summary>
    [Theory]
    [InlineData(0.9)]
    [InlineData(21.1)]
    [InlineData(double.NaN)]
    public void InvalidMinimumRatioIsRejected(double minimum)
        => Assert.Throws<ArgumentOutOfRangeException>(
            "minimumRatio", () => ColorContrast.EnsureRatio(0xFF000000, 0xFFFFFFFF, minimum));
}
