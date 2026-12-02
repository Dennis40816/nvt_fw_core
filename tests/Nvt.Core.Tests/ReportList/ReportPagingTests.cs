// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections;
using Nvt.Core.ReportList;
using Xunit;

namespace Nvt.Core.Tests.ReportList;

/// <summary>Characterizes shared paging ranges without a UI session or row materialization.</summary>
public sealed class ReportPagingTests
{
    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(1, 1, 1)]
    [InlineData(63, 64, 1)]
    [InlineData(64, 64, 1)]
    [InlineData(65, 64, 2)]
    [InlineData(128, 64, 2)]
    [InlineData(129, 64, 3)]
    [InlineData(int.MaxValue - 1, 1, int.MaxValue - 1)]
    [InlineData(int.MaxValue, 1, int.MaxValue)]
    [InlineData(int.MaxValue, 2, 1_073_741_824)]
    [InlineData(int.MaxValue, int.MaxValue - 1, 2)]
    [InlineData(int.MaxValue, int.MaxValue, 1)]
    public void PageCountsCoverEmptyBoundariesAndIntegerLimits(int count, int pageSize, int expected)
    {
        var source = new FactoryReadOnlyList<int>(count, static index => index);

        int actual = ReportPaging.GetPageCount(source, pageSize);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(1, 1, 0, 0, 1)]
    [InlineData(63, 64, 0, 0, 63)]
    [InlineData(64, 64, 0, 0, 64)]
    [InlineData(65, 64, 1, 64, 65)]
    [InlineData(127, 64, 1, 64, 127)]
    [InlineData(128, 64, 1, 64, 128)]
    [InlineData(129, 64, 2, 128, 129)]
    [InlineData(int.MaxValue, 1, int.MaxValue - 1, int.MaxValue - 1, int.MaxValue)]
    [InlineData(int.MaxValue, int.MaxValue, 0, 0, int.MaxValue)]
    public void LastWindowRetainsItsExclusiveEnd(int count, int pageSize, int pageIndex, int start, int endExclusive)
    {
        var source = new FactoryReadOnlyList<int>(count, static index => index);

        var actual = ReportPaging.GetWindow(source, pageSize, pageIndex);

        Assert.Equal((start, endExclusive), actual);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(4, 2)]
    public void ContainingPageRetainsIndexBoundaries(int index, int expected)
    {
        int actual = ReportPaging.GetContainingPage(index, 5, 2);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(int.MaxValue)]
    public void InvalidItemIndexRetainsItsException(int index)
    {
        var expected = new ArgumentOutOfRangeException("index");

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => ReportPaging.GetContainingPage(index, 3, 2));

        Assert.Equal("index", error.ParamName);
        Assert.Null(error.ActualValue);
        Assert.Equal(expected.Message, error.Message);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    public void EmptySourceHasNoContainingPage(int index)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => ReportPaging.GetContainingPage(index, 0, 1));

        Assert.Equal("index", error.ParamName);
        Assert.Null(error.ActualValue);
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(3)]
    [InlineData(int.MaxValue)]
    public void InvalidPageIndexRetainsItsActualValue(int pageIndex)
    {
        int[] source = [0, 1, 2, 3, 4];

        var error = Assert.Throws<ArgumentOutOfRangeException>(() => ReportPaging.GetWindow(source, 2, pageIndex));

        Assert.Equal("pageIndex", error.ParamName);
        Assert.Equal(pageIndex, error.ActualValue);
    }

    [Fact]
    public void EmptySourceRejectsTheFirstWindow()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => ReportPaging.GetWindow(Array.Empty<int>(), 1, 0));

        Assert.Equal("pageIndex", error.ParamName);
        Assert.Equal(0, error.ActualValue);
    }

    [Theory]
    [InlineData(int.MinValue)]
    [InlineData(-1)]
    [InlineData(0)]
    public void NonpositivePageSizeRetainsItsException(int pageSize)
    {
        int[] source = [0];

        AssertPageSizeFailure(() => ReportPaging.GetPageCount(source, pageSize), pageSize);
        AssertPageSizeFailure(() => ReportPaging.GetContainingPage(0, 1, pageSize), pageSize);
        AssertPageSizeFailure(() => ReportPaging.GetWindow(source, pageSize, 0), pageSize);
        AssertPageSizeFailure(() => ReportPaging.GetNextBatchEnd(source, pageSize, 0), pageSize);
        AssertPageSizeFailure(() => ReportPaging.GetRemainingBatch(1, 0, pageSize), pageSize);
        AssertPageSizeFailure(() => ReportPaging.GetVisibleRange(0, pageSize, 1), pageSize);
    }

    [Fact]
    public void DeferredRangeQueriesDoNotMaterializeRows()
    {
        int reads = 0;
        var source = new FactoryReadOnlyList<int>(int.MaxValue, index => { reads++; return index; });

        int pages = ReportPaging.GetPageCount(source, int.MaxValue);
        var remaining = ReportPaging.GetRemainingBatch(source.Count, 0, int.MaxValue);
        var firstWindow = ReportPaging.GetWindow(source, int.MaxValue, 0);
        int firstBatchEnd = ReportPaging.GetNextBatchEnd(source, int.MaxValue, 0);

        Assert.Equal(1, pages);
        Assert.Equal((int.MaxValue, int.MaxValue), remaining);
        Assert.Equal((0, int.MaxValue), firstWindow);
        Assert.Equal(int.MaxValue, firstBatchEnd);
        Assert.Equal(0, reads);
    }

    [Theory]
    [InlineData(0, 0, 1, 0, 0)]
    [InlineData(5, 0, 2, 5, 2)]
    [InlineData(5, 2, 2, 3, 2)]
    [InlineData(5, 4, 2, 1, 1)]
    [InlineData(5, 5, 2, 0, 0)]
    [InlineData(2, 1, int.MaxValue, 1, 1)]
    [InlineData(int.MaxValue, 0, int.MaxValue, int.MaxValue, int.MaxValue)]
    public void RemainingAndNextCountsDoNotCalculateAnOverflowingEnd(
        int totalCount, int visibleCount, int pageSize, int remaining, int next)
    {
        var actual = ReportPaging.GetRemainingBatch(totalCount, visibleCount, pageSize);

        Assert.Equal((remaining, next), actual);
    }

    [Theory]
    [InlineData(0, 0, 1, 0)]
    [InlineData(5, 0, 2, 2)]
    [InlineData(5, 2, 2, 4)]
    [InlineData(5, 4, 2, 5)]
    [InlineData(5, 5, 2, 5)]
    [InlineData(1, 1, int.MaxValue - 1, 1)]
    [InlineData(int.MaxValue, 0, int.MaxValue, int.MaxValue)]
    public void BatchEndsCoverDeferredPartialAndCompletedLoads(int count, int visibleCount, int pageSize, int expected)
    {
        var source = new FactoryReadOnlyList<int>(count, static index => index);

        int actual = ReportPaging.GetNextBatchEnd(source, pageSize, visibleCount);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void BatchOverflowPrecedesTheSourceCountRead()
    {
        int countReads = 0;
        var source = new CountOnlySource(() => { countReads++; throw new InvalidOperationException("Unexpected count read."); });

        Assert.Throws<OverflowException>(() => ReportPaging.GetNextBatchEnd(source, int.MaxValue, 1));

        Assert.Equal(0, countReads);
    }

    [Fact]
    public void WindowOverflowPrecedesTheFinalSourceCountRead()
    {
        int countReads = 0;
        var source = new CountOnlySource(() => ++countReads <= 2
            ? int.MaxValue
            : throw new InvalidOperationException("Unexpected final count read."));

        Assert.Throws<OverflowException>(() => ReportPaging.GetWindow(source, 2, 1_073_741_823));

        Assert.Equal(2, countReads);
    }

    [Fact]
    public void SuccessfulWindowRetainsAllThreeCountReads()
    {
        int countReads = 0;
        var source = new CountOnlySource(() => { countReads++; return 5; });

        var actual = ReportPaging.GetWindow(source, 2, 2);

        Assert.Equal((4, 5), actual);
        Assert.Equal(3, countReads);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(5, 2)]
    public void PageCountRetainsTheEmptyAndNonemptyReadCounts(int count, int expectedReads)
    {
        int countReads = 0;
        var source = new CountOnlySource(() => { countReads++; return count; });

        ReportPaging.GetPageCount(source, 2);

        Assert.Equal(expectedReads, countReads);
    }

    [Fact]
    public void SuccessfulBatchReadsTheSourceCountOnce()
    {
        int countReads = 0;
        var source = new CountOnlySource(() => { countReads++; return 5; });

        int actual = ReportPaging.GetNextBatchEnd(source, 2, 4);

        Assert.Equal(5, actual);
        Assert.Equal(1, countReads);
    }

    [Fact]
    public void SourceCountFailurePropagatesWithoutEnumeration()
    {
        var failure = new InvalidOperationException("Synthetic count failure.");
        var source = new CountOnlySource(() => throw failure);

        var error = Assert.Throws<InvalidOperationException>(() => ReportPaging.GetNextBatchEnd(source, 1, 0));

        Assert.Same(failure, error);
    }

    [Theory]
    [InlineData(0, 64, 64, 1, 64)]
    [InlineData(2, 64, 1, 129, 129)]
    [InlineData(int.MaxValue - 3, 1, 1, int.MaxValue - 2, int.MaxValue - 2)]
    [InlineData(int.MaxValue - 2, 1, 1, int.MaxValue - 1, int.MaxValue - 1)]
    public void VisibleRangesRetainOneBasedInclusiveBounds(int pageIndex, int pageSize, int visibleCount, int first, int last)
    {
        var actual = ReportPaging.GetVisibleRange(pageIndex, pageSize, visibleCount);

        Assert.Equal((first, last), actual);
    }

    [Theory]
    [InlineData(int.MaxValue, 2, 1)]
    [InlineData(int.MaxValue, 1, 1)]
    [InlineData(int.MaxValue - 1, 1, 1)]
    public void VisibleRangeRetainsProductAndIntermediateSumOverflows(int pageIndex, int pageSize, int visibleCount)
    {
        Assert.Throws<OverflowException>(() => ReportPaging.GetVisibleRange(pageIndex, pageSize, visibleCount));
    }

    [Fact]
    public void NullSourcesAreRejected()
    {
        var pagesError = Assert.Throws<ArgumentNullException>(() => ReportPaging.GetPageCount<object>(null!, 1));
        var windowError = Assert.Throws<ArgumentNullException>(() => ReportPaging.GetWindow<object>(null!, 1, 0));
        var batchError = Assert.Throws<ArgumentNullException>(() => ReportPaging.GetNextBatchEnd<object>(null!, 1, 0));

        Assert.Equal("items", pagesError.ParamName);
        Assert.Equal("items", windowError.ParamName);
        Assert.Equal("items", batchError.ParamName);
    }

    private static void AssertPageSizeFailure(Action calculate, int pageSize)
    {
        var expected = Assert.Throws<ArgumentOutOfRangeException>(() => ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize));

        var actual = Assert.Throws<ArgumentOutOfRangeException>(calculate);

        Assert.Equal("pageSize", actual.ParamName);
        Assert.Equal(pageSize, actual.ActualValue);
        Assert.Equal(expected.Message, actual.Message);
    }

    private sealed class CountOnlySource(Func<int> readCount) : IReadOnlyCollection<object>
    {
        public int Count => readCount();

        public IEnumerator<object> GetEnumerator() => throw new InvalidOperationException("Paging must not enumerate rows.");

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
