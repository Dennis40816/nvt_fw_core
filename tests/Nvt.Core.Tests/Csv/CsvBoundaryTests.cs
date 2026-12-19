// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Csv;
using Xunit;

namespace Nvt.Core.Tests.Csv;

public sealed class CsvBoundaryTests
{
    [Theory]
    [InlineData(",", "\",\"")]
    [InlineData(",value,", "\",value,\"")]
    [InlineData("\"\"", "\"\"\"\"\"\"")]
    [InlineData("\"value\"", "\"\"\"value\"\"\"")]
    public void QuoteEscapesSpecialCharactersAtFieldBoundaries(string value, string expected)
    {
        string actual = CsvQuoting.Quote(value);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("\r", "\"\r\"")]
    [InlineData("\n", "\"\n\"")]
    [InlineData("\t;", "\"\t;\"")]
    [InlineData("a\"\"b", "\"a\"\"\"\"b\"")]
    public void QuoteAlwaysPreservesContentWhileEscapingConsecutiveQuotes(string value, string expected)
    {
        string actual = CsvQuoting.QuoteAlways(value);

        Assert.Equal(expected, actual);
    }
}
