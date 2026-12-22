// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Theming;
using Xunit;

namespace Nvt.Core.Tests.Theming;

/// <summary>OKLCH conversion and gamut mapping.</summary>
public sealed class OklchTests
{
    /// <summary>Known sRGB colors convert to their published OKLCH values.</summary>
    [Theory]
    [InlineData(0xFFFF0000u, 0.627955, 0.257683, 29.2339)]
    [InlineData(0xFF00FF00u, 0.866440, 0.294827, 142.4953)]
    [InlineData(0xFF0000FFu, 0.452014, 0.313214, -95.9480)]
    public void PrimariesMatchReferenceValues(uint argb, double lightness, double chroma, double degrees)
    {
        Oklch color = Oklch.FromArgb(argb);

        Assert.Equal(lightness, color.Lightness, 1e-5);
        Assert.Equal(chroma, color.Chroma, 1e-5);
        Assert.Equal(degrees, color.Hue * 180 / Math.PI, 1e-3);
    }

    /// <summary>A grid over the sRGB cube, ends included, returns to the same bytes and alpha.</summary>
    [Fact]
    public void RoundTripKeepsEveryGridColor()
    {
        for (uint red = 0; red <= 255; red += 15)
        {
            for (uint green = 0; green <= 255; green += 15)
            {
                for (uint blue = 0; blue <= 255; blue += 15)
                {
                    uint argb = 0x7F000000 | (red << 16) | (green << 8) | blue;
                    Assert.Equal(argb, Oklch.FromArgb(argb).ToArgb(0x7F));
                }
            }
        }
    }

    /// <summary>Gamut mapping lowers chroma and keeps lightness and hue, up to 8-bit rounding.</summary>
    [Theory]
    [InlineData(0.3, 29)]
    [InlineData(0.5, 142)]
    [InlineData(0.7, 264)]
    [InlineData(0.9, 330)]
    public void OutOfGamutColorKeepsLightnessAndHue(double lightness, double degrees)
    {
        var wanted = new Oklch(lightness, 0.4, degrees * Math.PI / 180);

        Oklch mapped = Oklch.FromArgb(wanted.ToArgb(0xFF));

        Assert.True(mapped.Chroma < wanted.Chroma);
        Assert.True(mapped.Chroma > 0.03);
        Assert.Equal(lightness, mapped.Lightness, 0.005);
        Assert.Equal(Math.Cos(wanted.Hue), Math.Cos(mapped.Hue), 0.03);
        Assert.Equal(Math.Sin(wanted.Hue), Math.Sin(mapped.Hue), 0.03);
    }

    /// <summary>Lightness at or beyond an end of the scale gives black or white.</summary>
    [Theory]
    [InlineData(-0.1, 0xFF000000u)]
    [InlineData(0, 0xFF000000u)]
    [InlineData(1, 0xFFFFFFFFu)]
    [InlineData(1.1, 0xFFFFFFFFu)]
    public void LightnessEndsAreBlackAndWhite(double lightness, uint expected)
        => Assert.Equal(expected, new Oklch(lightness, 0.2, 1).ToArgb(0xFF));
}
