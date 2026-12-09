// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Theming;
using Xunit;

namespace Nvt.Core.Tests.Theming;

/// <summary>Seed derivation over fixed seed and token sets.</summary>
public sealed class ColorSeedTests
{
    private static readonly uint[] _defaultSeeds = [0xFF64748B, 0xFFC04A5C, 0xFF168043, 0xFF946000, 0xFF1557E9];

    // Neutral, tinted, saturated, translucent and achromatic sample tokens.
    private static readonly uint[] _tokens =
    [
        0xFF000000, 0xFFFFFFFF, 0xFF808080, 0xFFF1F5F9, 0xFF0F172A, 0xFF475569,
        0xFFFFF1F3, 0xFF861B2C, 0xFF69CF99, 0xFF1557E9, 0x331E293B, 0x00E2E8F0, 0xB30B1220,
    ];

    private static readonly uint[] _extremeSeeds =
    [
        0xFF000000, 0xFFFFFFFF, 0xFF808080, 0xFFFF0000, 0xFF00FF00,
        0xFF0000FF, 0xFF00FFFF, 0xFFFF00FF, 0xFFFFFF00,
    ];

    /// <summary>A seed equal to the default seed returns every token unchanged, whatever the seed alpha is.</summary>
    [Fact]
    public void DefaultSeedReturnsEveryTokenUnchanged()
    {
        foreach (uint defaultSeed in _defaultSeeds)
        {
            foreach (uint token in _tokens)
            {
                Assert.Equal(token, ColorSeed.Derive(token, defaultSeed, defaultSeed));
                Assert.Equal(token, ColorSeed.Derive(token, defaultSeed, defaultSeed & 0x00FFFFFF));
            }
        }
    }

    /// <summary>Every extreme seed keeps token alpha and lightness and at most doubles token chroma.</summary>
    [Fact]
    public void ExtremeSeedsKeepAlphaAndLightnessAndLimitChroma()
    {
        foreach (uint seed in _extremeSeeds)
        {
            foreach (uint defaultSeed in _defaultSeeds)
            {
                foreach (uint token in _tokens)
                {
                    uint derived = ColorSeed.Derive(token, defaultSeed, seed);
                    Oklch before = Oklch.FromArgb(token);
                    Oklch after = Oklch.FromArgb(derived);

                    Assert.Equal(token >> 24, derived >> 24);
                    Assert.Equal(before.Lightness, after.Lightness, 0.006);
                    Assert.True(after.Chroma <= (2 * before.Chroma) + 0.006, $"{token:X8} {defaultSeed:X8} {seed:X8}");
                }
            }
        }
    }

    /// <summary>A gray seed removes the color of every token.</summary>
    [Theory]
    [InlineData(0xFF000000u)]
    [InlineData(0xFFFFFFFFu)]
    [InlineData(0xFF808080u)]
    public void GraySeedGivesGrayTokens(uint seed)
    {
        foreach (uint token in _tokens)
        {
            uint derived = ColorSeed.Derive(token, 0xFF64748B, seed);

            Assert.Equal((derived >> 16) & 0xFF, (derived >> 8) & 0xFF);
            Assert.Equal((derived >> 8) & 0xFF, derived & 0xFF);
        }
    }

    /// <summary>The default seed itself, used as a token, moves onto a seed of equal lightness.</summary>
    [Fact]
    public void DefaultSeedTokenMovesToSeedOfEqualLightness()
    {
        const uint DefaultSeed = 0xFF64748B;
        Oklch origin = Oklch.FromArgb(DefaultSeed);
        uint seed = (origin with { Chroma = origin.Chroma * 1.5, Hue = origin.Hue + 2 }).ToArgb(0xFF);

        Oklch derived = Oklch.FromArgb(ColorSeed.Derive(DefaultSeed, DefaultSeed, seed));
        Oklch expected = Oklch.FromArgb(seed);

        Assert.Equal(expected.Lightness, derived.Lightness, 0.006);
        Assert.Equal(expected.Chroma, derived.Chroma, 0.006);
        Assert.Equal(Math.Cos(expected.Hue), Math.Cos(derived.Hue), 0.05);
        Assert.Equal(Math.Sin(expected.Hue), Math.Sin(derived.Hue), 0.05);
    }

    /// <summary>A saturated seed does not saturate a nearly neutral token.</summary>
    [Theory]
    [InlineData(0xFFF1F5F9u)]
    [InlineData(0xFF0F172Au)]
    [InlineData(0xFF475569u)]
    public void SaturatedSeedKeepsNeutralTokensMuted(uint token)
    {
        uint derived = ColorSeed.Derive(token, 0xFF64748B, 0xFFFF0000);

        Assert.NotEqual(token, derived);
        Assert.True(Oklch.FromArgb(derived).Chroma <= (2 * Oklch.FromArgb(token).Chroma) + 0.006);
    }

    /// <summary>A gray default seed defines no rule and is rejected.</summary>
    [Theory]
    [InlineData(0xFF000000u)]
    [InlineData(0xFFFFFFFFu)]
    [InlineData(0xFF808080u)]
    public void GrayDefaultSeedIsRejected(uint defaultSeed)
    {
        var error = Assert.Throws<ArgumentException>(() => ColorSeed.Derive(0xFF1557E9, defaultSeed, 0xFFFF0000));

        Assert.Equal("defaultSeed", error.ParamName);
    }
}
