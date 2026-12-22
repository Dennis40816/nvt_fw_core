// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.Theming;

/// <summary>Derives the colors of one color family from a seed color.</summary>
public static class ColorSeed
{
    private const double MaximumChromaScale = 2;
    private const double MinimumDefaultSeedChroma = 0.001;

    /// <summary>
    /// Moves a default token color from the family's default seed to another seed, in OKLCH.
    /// The result keeps the lightness and alpha of the token. Its hue is the token hue turned by the hue
    /// difference between the two seeds. Its chroma is the token chroma multiplied by the chroma of the seed
    /// divided by the chroma of the default seed, with a factor of at most 2. A color outside sRGB loses chroma.
    /// </summary>
    /// <param name="token">The default token color as <c>0xAARRGGBB</c>.</param>
    /// <param name="defaultSeed">The default seed of the token's family. It must not be a gray. Alpha is ignored.</param>
    /// <param name="seed">The wanted seed. Alpha is ignored. A gray seed gives gray tokens.</param>
    /// <returns>
    /// The derived color as <c>0xAARRGGBB</c>. When <paramref name="seed"/> has the RGB channels of
    /// <paramref name="defaultSeed"/>, this is <paramref name="token"/> unchanged.
    /// </returns>
    /// <exception cref="ArgumentException"><paramref name="defaultSeed"/> is a gray, so it defines no hue or chroma scale.</exception>
    public static uint Derive(uint token, uint defaultSeed, uint seed)
    {
        Oklch origin = Oklch.FromArgb(defaultSeed);
        if (origin.Chroma < MinimumDefaultSeedChroma)
        {
            throw new ArgumentException("The default seed must have a hue; a gray is not allowed.", nameof(defaultSeed));
        }

        if (((seed ^ defaultSeed) & 0x00FFFFFF) == 0) return token;

        Oklch source = Oklch.FromArgb(token);
        Oklch target = Oklch.FromArgb(seed);
        double scale = Math.Min(target.Chroma / origin.Chroma, MaximumChromaScale);
        return new Oklch(source.Lightness, source.Chroma * scale, source.Hue + target.Hue - origin.Hue)
            .ToArgb(Srgb.Alpha(token));
    }
}
