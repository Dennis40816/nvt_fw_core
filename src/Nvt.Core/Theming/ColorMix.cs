// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.Theming;

/// <summary>Mixes colors packed as <c>0xAARRGGBB</c>.</summary>
public static class ColorMix
{
    /// <summary>
    /// Interpolates each channel, alpha included, between two colors in gamma-encoded sRGB.
    /// A channel halfway between two values rounds to the even one.
    /// </summary>
    /// <param name="from">The color at amount 0.</param>
    /// <param name="to">The color at amount 1.</param>
    /// <param name="amount">The share of <paramref name="to"/>, from 0 to 1.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="amount"/> is not from 0 to 1.</exception>
    public static uint Blend(uint from, uint to, double amount)
    {
        if (!(amount is >= 0 and <= 1)) throw new ArgumentOutOfRangeException(nameof(amount));

        byte Channel(byte start, byte end) => (byte)Math.Round(start + (amount * (end - start)));

        return Srgb.Pack(
            Channel(Srgb.Alpha(from), Srgb.Alpha(to)),
            Channel(Srgb.Red(from), Srgb.Red(to)),
            Channel(Srgb.Green(from), Srgb.Green(to)),
            Channel(Srgb.Blue(from), Srgb.Blue(to)));
    }
}
