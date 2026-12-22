// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.Theming;

/// <summary>A color in OKLCH: perceptual lightness from 0 to 1, chroma, and hue in radians.</summary>
internal readonly record struct Oklch(double Lightness, double Chroma, double Hue)
{
    private const double GamutTolerance = 1e-6;
    private const int SearchSteps = 32;

    /// <summary>Converts the RGB channels of an sRGB color. Alpha is not part of the result.</summary>
    public static Oklch FromArgb(uint argb)
    {
        double red = Srgb.ToLinear(Srgb.Red(argb));
        double green = Srgb.ToLinear(Srgb.Green(argb));
        double blue = Srgb.ToLinear(Srgb.Blue(argb));
        double l = Math.Cbrt((0.4122214708 * red) + (0.5363325363 * green) + (0.0514459929 * blue));
        double m = Math.Cbrt((0.2119034982 * red) + (0.6806995451 * green) + (0.1073969566 * blue));
        double s = Math.Cbrt((0.0883024619 * red) + (0.2817188376 * green) + (0.6299787005 * blue));
        double a = (1.9779984951 * l) - (2.4285922050 * m) + (0.4505937099 * s);
        double b = (0.0259040371 * l) + (0.7827717662 * m) - (0.8086757660 * s);
        return new Oklch(
            (0.2104542553 * l) + (0.7936177850 * m) - (0.0040720468 * s),
            Math.Sqrt((a * a) + (b * b)),
            Math.Atan2(b, a));
    }

    /// <summary>
    /// Converts to sRGB. A color outside the sRGB gamut keeps its lightness and hue and loses chroma.
    /// Lightness at or beyond 0 gives black, and lightness at or beyond 1 gives white.
    /// </summary>
    public uint ToArgb(byte alpha)
    {
        if (Lightness <= 0) return Srgb.Pack(alpha, 0, 0, 0);
        if (Lightness >= 1) return Srgb.Pack(alpha, byte.MaxValue, byte.MaxValue, byte.MaxValue);

        var linear = ToLinear(Chroma);
        if (!IsInGamut(linear))
        {
            double inside = 0;
            double outside = Chroma;
            for (int step = 0; step < SearchSteps; step++)
            {
                double middle = (inside + outside) / 2;
                if (IsInGamut(ToLinear(middle))) inside = middle;
                else outside = middle;
            }

            linear = ToLinear(inside);
        }

        return Srgb.Pack(alpha, Srgb.FromLinear(linear.Red), Srgb.FromLinear(linear.Green), Srgb.FromLinear(linear.Blue));
    }

    private (double Red, double Green, double Blue) ToLinear(double chroma)
    {
        double a = chroma * Math.Cos(Hue);
        double b = chroma * Math.Sin(Hue);
        double l = Cube(Lightness + (0.3963377774 * a) + (0.2158037573 * b));
        double m = Cube(Lightness - (0.1055613458 * a) - (0.0638541728 * b));
        double s = Cube(Lightness - (0.0894841775 * a) - (1.2914855480 * b));
        return (
            (4.0767416621 * l) - (3.3077115913 * m) + (0.2309699292 * s),
            (-1.2684380046 * l) + (2.6097574011 * m) - (0.3413193965 * s),
            (-0.0041960863 * l) - (0.7034186147 * m) + (1.7076147010 * s));
    }

    private static bool IsInGamut((double Red, double Green, double Blue) linear)
        => IsInRange(linear.Red) && IsInRange(linear.Green) && IsInRange(linear.Blue);

    private static bool IsInRange(double channel) => channel is >= -GamutTolerance and <= 1 + GamutTolerance;

    private static double Cube(double value) => value * value * value;
}
