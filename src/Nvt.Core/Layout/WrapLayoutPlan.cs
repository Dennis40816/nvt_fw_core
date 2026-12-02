// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.Layout;

/// <summary>An immutable numeric layout with positions in input order and a total size.</summary>
public sealed class WrapLayoutPlan
{
    internal WrapLayoutPlan((int Index, double X, double Y)[] items, double width, double height)
    {
        Items = Array.AsReadOnly(items);
        Width = width;
        Height = height;
    }

    /// <summary>Gets input indexes and positions. The plan owns the underlying storage.</summary>
    public IReadOnlyList<(int Index, double X, double Y)> Items { get; }

    /// <summary>Gets the maximum row width, preserving incremental width calculations.</summary>
    public double Width { get; }

    /// <summary>Gets the sum of row heights plus the spacing between rows.</summary>
    public double Height { get; }
}
