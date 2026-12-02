// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.Layout;

/// <summary>Wraps numeric item sizes and optionally balances a single-item last row.</summary>
public static class BalancedWrapLayout
{
    /// <summary>Calculates an immutable layout in input order without retaining the input sizes.</summary>
    /// <param name="itemSizes">Sizes of participating items; zero-size items still consume spacing.</param>
    /// <param name="availableWidth">Wrapping width; NaN and either infinity mean unlimited width, and negative finite values mean zero.</param>
    /// <param name="itemSpacing">Horizontal spacing between items, used without normalization.</param>
    /// <param name="lineSpacing">Vertical spacing between rows, used without normalization.</param>
    /// <param name="balanceLastRow">Whether the preceding row's last item can join a single-item last row.</param>
    /// <returns>Input indexes, positions and total size, with no UI objects or retained rows.</returns>
    public static WrapLayoutPlan Calculate(
        IReadOnlyList<(double Width, double Height)> itemSizes, double availableWidth,
        double itemSpacing, double lineSpacing, bool balanceLastRow)
    {
        ArgumentNullException.ThrowIfNull(itemSizes);

        var maxWidth = double.IsInfinity(availableWidth) || double.IsNaN(availableWidth)
            ? double.PositiveInfinity
            : Math.Max(0, availableWidth);
        var rows = BuildRows(itemSizes, maxWidth, itemSpacing);
        BalanceRows(rows, itemSizes, maxWidth, itemSpacing, balanceLastRow);
        return BuildPlan(rows, itemSizes, itemSpacing, lineSpacing);
    }

    private static List<Row> BuildRows(
        IReadOnlyList<(double Width, double Height)> itemSizes, double maxWidth, double itemSpacing)
    {
        var rows = new List<Row>();
        var current = new Row();

        for (var index = 0; index < itemSizes.Count; index++)
        {
            var desired = itemSizes[index];
            var nextWidth = current.Items.Count == 0
                ? desired.Width
                : current.Width + itemSpacing + desired.Width;
            if (current.Items.Count > 0 && nextWidth > maxWidth)
            {
                rows.Add(current);
                current = new Row();
            }

            current.Insert(current.Items.Count, index, desired, itemSpacing);
        }

        if (current.Items.Count > 0)
        {
            rows.Add(current);
        }

        return rows;
    }

    private static void BalanceRows(
        List<Row> rows, IReadOnlyList<(double Width, double Height)> itemSizes,
        double maxWidth, double itemSpacing, bool balanceLastRow)
    {
        if (!balanceLastRow || rows.Count < 2 || double.IsInfinity(maxWidth))
        {
            return;
        }

        var last = rows[^1];
        var previous = rows[^2];
        if (last.Items.Count != 1 || previous.Items.Count <= 1)
        {
            return;
        }

        var moved = previous.Items[^1];
        var balancedLastWidth = last.Width + itemSpacing + itemSizes[moved].Width;
        if (balancedLastWidth > maxWidth)
        {
            return;
        }

        previous.RemoveLast(itemSizes, itemSpacing);
        last.Insert(0, moved, itemSizes[moved], itemSpacing);
    }

    private static WrapLayoutPlan BuildPlan(
        List<Row> rows, IReadOnlyList<(double Width, double Height)> itemSizes,
        double itemSpacing, double lineSpacing)
    {
        var width = rows.Count == 0 ? 0 : rows.Max(static row => row.Width);
        var height = rows.Count == 0
            ? 0
            : rows.Sum(static row => row.Height) + (rows.Count - 1) * lineSpacing;
        var items = new (int Index, double X, double Y)[itemSizes.Count];
        var y = 0d;
        foreach (var row in rows)
        {
            var x = 0d;
            foreach (var index in row.Items)
            {
                var desired = itemSizes[index];
                items[index] = (index, x, y);
                x += desired.Width + itemSpacing;
            }

            y += row.Height + lineSpacing;
        }

        return new WrapLayoutPlan(items, width, height);
    }

    // Mutable rows are local to Calculate. Incremental widths preserve the original floating-point order.
    private sealed class Row
    {
        public List<int> Items { get; } = new();

        public double Width { get; private set; }

        public double Height { get; private set; }

        public void Insert(int position, int index, (double Width, double Height) size, double itemSpacing)
        {
            Width += Items.Count == 0 ? size.Width : itemSpacing + size.Width;
            Height = Math.Max(Height, size.Height);
            Items.Insert(position, index);
        }

        public void RemoveLast(IReadOnlyList<(double Width, double Height)> itemSizes, double itemSpacing)
        {
            var size = itemSizes[Items[^1]];
            Items.RemoveAt(Items.Count - 1);
            Width -= Items.Count == 0 ? size.Width : itemSpacing + size.Width;
            Height = Items.Count == 0
                ? 0
                : Items.Max(index => itemSizes[index].Height);
        }
    }
}
