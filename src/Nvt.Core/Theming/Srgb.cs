// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.Theming;

/// <summary>Channel access and the sRGB transfer function for colors packed as <c>0xAARRGGBB</c>.</summary>
internal static class Srgb
{
    public static byte Alpha(uint argb) => (byte)(argb >> 24);

    public static byte Red(uint argb) => (byte)(argb >> 16);

    public static byte Green(uint argb) => (byte)(argb >> 8);

    public static byte Blue(uint argb) => (byte)argb;

    public static uint Pack(byte alpha, byte red, byte green, byte blue)
        => ((uint)alpha << 24) | ((uint)red << 16) | ((uint)green << 8) | blue;

    public static double ToLinear(byte channel)
    {
        double value = channel / 255.0;
        return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    public static byte FromLinear(double linear)
    {
        double clamped = Math.Clamp(linear, 0, 1);
        double value = clamped <= 0.0031308 ? clamped * 12.92 : (1.055 * Math.Pow(clamped, 1 / 2.4)) - 0.055;
        return (byte)Math.Round(value * 255, MidpointRounding.AwayFromZero);
    }
}
