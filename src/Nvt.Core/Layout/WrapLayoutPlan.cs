// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.Layout;

/// <summary>An immutable numeric layout with positions in input order and a total size.</summary>
public sealed class WrapLayoutPlan
{
    internal WrapLayoutPlan((double X, double Y)[] positions, double width, double height)
    {
        Positions = Array.AsReadOnly(positions);
        Width = width;
        Height = height;
    }

    /// <summary>Gets positions in input order. The plan owns the underlying storage.</summary>
    public IReadOnlyList<(double X, double Y)> Positions { get; }

    /// <summary>Gets the maximum row width, preserving incremental width calculations.</summary>
    public double Width { get; }

    /// <summary>Gets the sum of row heights plus the spacing between rows.</summary>
    public double Height { get; }
}
