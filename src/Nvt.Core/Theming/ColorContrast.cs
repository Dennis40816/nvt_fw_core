// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.Theming;

/// <summary>
/// WCAG 2 contrast of sRGB colors packed as <c>0xAARRGGBB</c>. Alpha does not enter a ratio:
/// composite a translucent color over its backdrop before you measure it.
/// </summary>
public static class ColorContrast
{
    private const int SearchSteps = 32;

    /// <summary>Returns the WCAG contrast ratio of two colors, from 1 to 21. The order does not matter.</summary>
    /// <param name="first">One color.</param>
    /// <param name="second">The other color.</param>
    public static double Ratio(uint first, uint second)
    {
        double a = RelativeLuminance(first);
        double b = RelativeLuminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    /// <summary>
    /// Raises the contrast of a foreground to a minimum by changing only its OKLCH lightness.
    /// Hue and alpha stay. Chroma drops only where sRGB cannot hold it at the new lightness.
    /// </summary>
    /// <param name="foreground">The color to adjust.</param>
    /// <param name="background">The color behind it.</param>
    /// <param name="minimumRatio">The wanted WCAG contrast ratio, from 1 to 21.</param>
    /// <returns>
    /// <paramref name="foreground"/> unchanged when it already meets the ratio. Otherwise the color that meets
    /// the ratio with the smaller lightness change, darker or lighter than the background. When no lightness
    /// meets the ratio, black or white with the foreground alpha, whichever contrasts more with the background.
    /// Use <see cref="Ratio"/> to detect that case.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="minimumRatio"/> is not from 1 to 21.</exception>
    public static uint EnsureRatio(uint foreground, uint background, double minimumRatio)
    {
        if (!(minimumRatio is >= 1 and <= 21)) throw new ArgumentOutOfRangeException(nameof(minimumRatio));
        if (Ratio(foreground, background) >= minimumRatio) return foreground;

        Oklch color = Oklch.FromArgb(foreground);
        byte alpha = Srgb.Alpha(foreground);
        var darker = FindNearest(color, alpha, 0, background, minimumRatio);
        var lighter = FindNearest(color, alpha, 1, background, minimumRatio);
        if (darker is { } down)
        {
            return lighter is { } up && up.Change < down.Change ? up.Argb : down.Argb;
        }

        if (lighter is { } only) return only.Argb;

        uint black = Srgb.Pack(alpha, 0, 0, 0);
        uint white = Srgb.Pack(alpha, byte.MaxValue, byte.MaxValue, byte.MaxValue);
        return Ratio(black, background) >= Ratio(white, background) ? black : white;
    }

    /// <summary>Returns the WCAG relative luminance of the RGB channels, from 0 to 1.</summary>
    internal static double RelativeLuminance(uint argb)
        => (0.2126 * Srgb.ToLinear(Srgb.Red(argb)))
            + (0.7152 * Srgb.ToLinear(Srgb.Green(argb)))
            + (0.0722 * Srgb.ToLinear(Srgb.Blue(argb)));

    // Searches between the current lightness, which fails, and one end of the lightness scale.
    // The returned color is always one that was measured and passed.
    private static (uint Argb, double Change)? FindNearest(
        Oklch color, byte alpha, double end, uint background, double minimumRatio)
    {
        double backgroundLuminance = RelativeLuminance(background);
        bool Passes(uint candidate)
        {
            bool onWantedSide = end > 0
                ? RelativeLuminance(candidate) > backgroundLuminance
                : RelativeLuminance(candidate) < backgroundLuminance;
            return onWantedSide && Ratio(candidate, background) >= minimumRatio;
        }

        uint best = (color with { Lightness = end }).ToArgb(alpha);
        if (!Passes(best)) return null;

        double passing = end;
        double failing = color.Lightness;
        for (int step = 0; step < SearchSteps; step++)
        {
            double middle = (passing + failing) / 2;
            uint candidate = (color with { Lightness = middle }).ToArgb(alpha);
            if (Passes(candidate))
            {
                passing = middle;
                best = candidate;
            }
            else
            {
                failing = middle;
            }
        }

        return (best, Math.Abs(passing - color.Lightness));
    }
}
