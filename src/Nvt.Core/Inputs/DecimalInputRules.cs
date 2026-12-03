// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Globalization;

namespace Nvt.Core.Inputs;

/// <summary>Pure decimal input parsing, stepping, bounds and display rules.</summary>
public static class DecimalInputRules
{
    /// <summary>Parses invariant Float syntax, then snaps to the step before clamping.</summary>
    /// <remarks>
    /// Invalid or empty text returns false. Midpoints round away from zero.
    /// Arithmetic overflow propagates before clamping.
    /// </remarks>
    public static bool TryParseText(string? text, decimal step, bool snapToStep,
        decimal minimum, decimal maximum, out decimal value)
    {
        value = default;
        text = text?.Trim();
        if (string.IsNullOrWhiteSpace(text) ||
            !decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            return false;
        }

        if (snapToStep && step > 0)
        {
            var steps = Math.Round(parsed / step, 0, MidpointRounding.AwayFromZero);
            parsed = steps * step;
        }

        value = Clamp(parsed, minimum, maximum);
        return true;
    }

    /// <summary>Clamps without snapping, checking the lower bound before the upper bound.</summary>
    /// <remarks>Callers must supply ordered bounds; reversed bounds retain lower-first behavior.</remarks>
    public static decimal Clamp(decimal value, decimal minimum, decimal maximum)
    {
        if (value < minimum)
        {
            return minimum;
        }

        if (value > maximum)
        {
            return maximum;
        }

        return value;
    }

    /// <summary>Applies steps to a start value, then clamps; null means no change should be published.</summary>
    /// <remarks>
    /// A <paramref name="step"/> of zero or less and a zero delta return null.
    /// Step counts round away from zero when snapping.
    /// </remarks>
    public static decimal? ApplySteps(decimal startValue, decimal steps, decimal step, bool snapToStep,
        decimal minimum, decimal maximum)
    {
        var delta = CalculateDelta(steps, step, snapToStep);
        if (delta is null || delta == 0)
        {
            return null;
        }

        return Clamp(startValue + delta.Value, minimum, maximum);
    }

    /// <summary>Applies upward drag distance from a start value, using at least one pixel per step.</summary>
    /// <remarks>
    /// A <paramref name="step"/> of zero or less returns null. A zero drag delta still returns the clamped
    /// start value. The distance conversion runs before the step check, so it can overflow even then.
    /// Decimal arithmetic also overflows before clamping.
    /// </remarks>
    public static decimal? ApplyDrag(decimal startValue, double deltaPixels, double pixelsPerStep,
        decimal step, bool snapToStep, decimal minimum, decimal maximum)
        => ApplyDrag(startValue, deltaPixels, pixelsPerStep, step, snapToStep, false, minimum, maximum);

    /// <summary>Applies drag distance, optionally rounding only drag step counts to whole steps.</summary>
    /// <remarks>
    /// Step counts round away from zero at midpoints when either rounding flag is true.
    /// The start value is not snapped. Bounds, no-op and overflow rules match the original overload.
    /// </remarks>
    public static decimal? ApplyDrag(decimal startValue, double deltaPixels, double pixelsPerStep,
        decimal step, bool snapToStep, bool wholeDragSteps, decimal minimum, decimal maximum)
    {
        var stepPixels = Math.Max(1.0, pixelsPerStep);
        var steps = (decimal)(deltaPixels / stepPixels);
        var delta = CalculateDelta(steps, step, snapToStep || wholeDragSteps);
        if (delta is null)
        {
            return null;
        }

        return Clamp(startValue + delta.Value, minimum, maximum);
    }

    /// <summary>Formats with invariant culture; a null, empty or whitespace format uses default formatting.</summary>
    public static string Format(decimal value, string? format)
    {
        if (string.IsNullOrWhiteSpace(format))
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        return value.ToString(format, CultureInfo.InvariantCulture);
    }

    private static decimal? CalculateDelta(decimal steps, decimal step, bool snapToStep)
    {
        if (step <= 0)
        {
            return null;
        }

        if (snapToStep)
        {
            steps = Math.Round(steps, 0, MidpointRounding.AwayFromZero);
        }

        return steps * step;
    }
}
