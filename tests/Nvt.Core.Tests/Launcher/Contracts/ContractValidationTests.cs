// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Contracts;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Contracts;

/// <summary>Checks the shared Launcher lowercase-hex helpers directly.</summary>
public sealed class ContractValidationTests
{
    private const string LowerSha256 = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    /// <summary>A SHA-256 digest is exactly 64 lowercase hex characters.</summary>
    [Theory]
    [InlineData(LowerSha256, true)]
    [InlineData("0123456789ABCDEF0123456789abcdef0123456789abcdef0123456789abcdef", false)]
    [InlineData("g123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", false)]
    [InlineData("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcde", false)]
    [InlineData(LowerSha256 + "0", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsLowerSha256AcceptsOnlySixtyFourLowercaseHexCharacters(string? value, bool accepted)
    {
        Assert.Equal(accepted, ContractValidation.IsLowerSha256(value));
    }

    /// <summary>A source commit is exactly 40 lowercase hex characters.</summary>
    [Theory]
    [InlineData(40, true)]
    [InlineData(39, false)]
    [InlineData(41, false)]
    [InlineData(64, false)]
    public void IsLowerSourceCommitAcceptsOnlyFortyCharacters(int length, bool accepted)
    {
        Assert.Equal(accepted, ContractValidation.IsLowerSourceCommit(new string('a', length)));
    }

    /// <summary>The length check is exact, and every character must be lowercase hex.</summary>
    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef", 32, true)]
    [InlineData("0123456789abcdef0123456789abcdef", 31, false)]
    [InlineData("0123456789abcdef0123456789abcdef", 33, false)]
    [InlineData("0123456789abcdef0123456789abcdeF", 32, false)]
    [InlineData("0123456789abcdef0123456789abcde-", 32, false)]
    [InlineData(null, 0, false)]
    public void IsLowerHexChecksTheExactLengthAndEveryCharacter(string? value, int length, bool accepted)
    {
        Assert.Equal(accepted, ContractValidation.IsLowerHex(value, length));
    }
}
