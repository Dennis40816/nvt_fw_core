// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.ReportList;

/// <summary>Calculates fixed windows and cumulative batches without reading or publishing rows.</summary>
/// <remarks>Source counts must remain stable. Count reads retain the paging models' evaluation order.</remarks>
public static class ReportPaging
{
    /// <summary>Counts pages without adding the page size to the source count.</summary>
    /// <typeparam name="T">The source item type.</typeparam>
    /// <param name="items">The source whose count remains stable.</param>
    /// <param name="pageSize">The positive number of rows per page.</param>
    /// <returns>Zero for an empty source; otherwise the checked ceiling of count divided by size.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pageSize"/> is not positive.</exception>
    public static int GetPageCount<T>(IReadOnlyCollection<T> items, int pageSize)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
        return items.Count == 0 ? 0 : checked(((items.Count - 1) / pageSize) + 1);
    }

    /// <summary>Finds the page containing a valid source index.</summary>
    /// <param name="index">The zero-based source index.</param>
    /// <param name="totalCount">The nonnegative source count.</param>
    /// <param name="pageSize">The positive number of rows per page.</param>
    /// <returns>The zero-based containing page.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pageSize"/> is not positive or <paramref name="index"/> is outside the source.</exception>
    public static int GetContainingPage(int index, int totalCount, int pageSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
        if ((uint)index >= (uint)totalCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return index / pageSize;
    }

    /// <summary>Calculates a validated fixed window with checked end addition before clamping.</summary>
    /// <typeparam name="T">The source item type.</typeparam>
    /// <param name="items">The source whose count remains stable.</param>
    /// <param name="pageSize">The positive number of rows per page.</param>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The zero-based start and exclusive end of the window.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pageSize"/> is not positive or <paramref name="pageIndex"/> is outside the page count.</exception>
    /// <exception cref="OverflowException">Checked start or end arithmetic overflows before reading the final source count.</exception>
    public static (int Start, int EndExclusive) GetWindow<T>(IReadOnlyCollection<T> items, int pageSize, int pageIndex)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, GetPageCount(items, pageSize));
        int start = checked(pageIndex * pageSize);
        int endExclusive = GetNextBatchEnd(items, pageSize, start);
        return (start, endExclusive);
    }

    /// <summary>Calculates the next exclusive end, checking addition before reading the source count.</summary>
    /// <typeparam name="T">The source item type.</typeparam>
    /// <param name="items">The source whose count remains stable.</param>
    /// <param name="pageSize">The positive batch size.</param>
    /// <param name="visibleCount">The nonnegative loaded count or window start.</param>
    /// <returns>The smaller of the checked batch end and the source count.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="items"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pageSize"/> is not positive.</exception>
    /// <exception cref="OverflowException">The batch end overflows, even when clamping would fit.</exception>
    public static int GetNextBatchEnd<T>(IReadOnlyCollection<T> items, int pageSize, int visibleCount)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
        return Math.Min(checked(visibleCount + pageSize), items.Count);
    }

    /// <summary>Calculates remaining and next-batch counts without checked end addition.</summary>
    /// <param name="totalCount">The nonnegative source count.</param>
    /// <param name="visibleCount">The loaded count between zero and the source count.</param>
    /// <param name="pageSize">The positive batch size.</param>
    /// <returns>The remaining count and the number of rows in the next batch.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pageSize"/> is not positive.</exception>
    public static (int RemainingCount, int NextCount) GetRemainingBatch(int totalCount, int visibleCount, int pageSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
        int remainingCount = totalCount - visibleCount;
        return (remainingCount, Math.Min(pageSize, remainingCount));
    }

    /// <summary>Calculates the one-based bounds of a nonempty visible window.</summary>
    /// <param name="pageIndex">The nonnegative current page index.</param>
    /// <param name="pageSize">The positive number of rows per page.</param>
    /// <param name="visibleCount">The positive number of rows currently visible.</param>
    /// <returns>The inclusive first and last positions, retaining checked intermediate sums.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="pageSize"/> is not positive.</exception>
    /// <exception cref="OverflowException">A checked product or intermediate sum overflows.</exception>
    public static (int First, int Last) GetVisibleRange(int pageIndex, int pageSize, int visibleCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
        int first = checked((pageIndex * pageSize) + 1);
        int last = checked(first + visibleCount - 1);
        return (first, last);
    }
}
