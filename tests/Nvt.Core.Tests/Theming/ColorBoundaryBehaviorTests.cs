// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Theming;
using Xunit;

namespace Nvt.Core.Tests.Theming;

/// <summary>Color identity and translucent contrast fallback contracts.</summary>
public sealed class ColorBoundaryBehaviorTests
{
    /// <summary>Mixing one color with itself preserves every channel at any blend amount.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(0.25)]
    [InlineData(0.5)]
    [InlineData(0.75)]
    [InlineData(1)]
    public void BlendingIdenticalColorsPreservesTheColor(double amount)
    {
        const uint Color = 0x375B91D3;

        uint actual = ColorMix.Blend(Color, Color, amount);

        Assert.Equal(Color, actual);
    }

    /// <summary>An unreachable ratio chooses the better endpoint without making the foreground opaque.</summary>
    [Theory]
    [InlineData(0x00777777u, 0xFF808080u, 0x00000000u)]
    [InlineData(0x80777777u, 0xFF808080u, 0x80000000u)]
    [InlineData(0x00777777u, 0xFF404040u, 0x00FFFFFFu)]
    [InlineData(0x80777777u, 0xFF404040u, 0x80FFFFFFu)]
    public void UnreachableContrastPreservesAlphaAtTheBetterEndpoint(uint foreground, uint background, uint expected)
    {
        uint actual = ColorContrast.EnsureRatio(foreground, background, 21);

        Assert.Equal(expected, actual);
    }
}
