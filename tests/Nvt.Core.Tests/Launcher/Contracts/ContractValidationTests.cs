// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Launcher.Contracts;
using Xunit;

namespace Nvt.Core.Tests.Launcher.Contracts;

/// <summary>Checks the shared Launcher guard and lowercase-hex helpers directly.</summary>
public sealed class ContractValidationTests
{
    private const string LowerSha256 = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    /// <summary>Catalog paths use the public structural check independently of the package extension.</summary>
    [Fact]
    public void SafeRelativePathIsPublicAndAcceptsPortableNames()
    {
        Assert.True(typeof(ContractValidation).IsPublic);
        Assert.NotNull(typeof(ContractValidation).GetMethod(nameof(ContractValidation.IsSafeRelativePath)));
        Assert.NotNull(typeof(ContractValidation).GetMethod(nameof(ContractValidation.IsLowerHex)));
        Assert.True(ContractValidation.IsSafeRelativePath("packages/update.zip"));
        Assert.True(ContractValidation.IsSafeRelativePath("packages/file.bin"));
        Assert.True(ContractValidation.IsSafeRelativePath(new string('a', 512)));
        Assert.False(ContractValidation.IsSafeRelativePath(new string('a', 513)));
    }

    /// <summary>Unsafe catalog paths and Windows device names fail before filesystem access.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("/absolute.zip")]
    [InlineData(@"packages\file.zip")]
    [InlineData("packages:file.zip")]
    [InlineData("packages/\u0001.zip")]
    [InlineData("packages//file.zip")]
    [InlineData("packages/./file.zip")]
    [InlineData("packages/../file.zip")]
    [InlineData("packages/name /file.zip")]
    [InlineData("packages/name./file.zip")]
    [InlineData("packages/CON/update.zip")]
    [InlineData("packages/nul.zip")]
    [InlineData("packages/COM1.bin/update.zip")]
    [InlineData("packages/LPT9/update.zip")]
    [InlineData("packages/CONIN$/update.zip")]
    public void UnsafePackagePathShapesFailClosed(string? path)
    {
        Assert.False(ContractValidation.IsSafeRelativePath(path));
    }

    /// <summary>An accepted condition returns the value, not the message or the parameter name.</summary>
    [Fact]
    public void RejectOrReturnReturnsTheValueWhenTheConditionIsFalse()
    {
        Assert.Equal("value", ContractValidation.RejectOrReturn(false, "message", "parameter", "value"));
    }

    /// <summary>A rejected condition throws with the given message and parameter name.</summary>
    [Fact]
    public void RejectOrReturnThrowsTheMessageAndParameterWhenTheConditionIsTrue()
    {
        ArgumentException error = Assert.Throws<ArgumentException>(
            () => ContractValidation.RejectOrReturn(true, "message", "parameter", "value"));
        Assert.Equal("parameter", error.ParamName);
        Assert.StartsWith("message", error.Message, StringComparison.Ordinal);
    }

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
