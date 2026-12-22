// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Theming;
using Xunit;

namespace Nvt.Core.Tests.Theming;

/// <summary>Channel mixing in sRGB.</summary>
public sealed class ColorMixTests
{
    /// <summary>Fixed samples of surface, black and white mixes, with alpha and ties to even.</summary>
    [Theory]
    [InlineData(0xFFFFFFFFu, 0xFF1557E9u, 0.07, 0xFFEFF3FDu)]
    [InlineData(0xFFFFFFFFu, 0xFF1557E9u, 0.034, 0xFFF7F9FEu)]
    [InlineData(0xFF111827u, 0xFF5FA5FAu, 0.12, 0xFF1A2940u)]
    [InlineData(0xFF1557E9u, 0xFF000000u, 0.18, 0xFF1147BFu)]
    [InlineData(0xFF5FA5FAu, 0xFFFFFFFFu, 0.30, 0xFF8FC0FCu)]
    [InlineData(0x00000000u, 0xFF010305u, 0.5, 0x80000202u)]
    [InlineData(0x12345678u, 0x9ABCDEF0u, 0, 0x12345678u)]
    [InlineData(0x12345678u, 0x9ABCDEF0u, 1, 0x9ABCDEF0u)]
    public void BlendInterpolatesEveryChannel(uint from, uint to, double amount, uint expected)
        => Assert.Equal(expected, ColorMix.Blend(from, to, amount));

    /// <summary>Amounts outside 0 to 1 are rejected.</summary>
    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    [InlineData(double.NaN)]
    public void InvalidAmountIsRejected(double amount)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => ColorMix.Blend(0xFF000000, 0xFFFFFFFF, amount));

        Assert.Equal("amount", error.ParamName);
    }
}
