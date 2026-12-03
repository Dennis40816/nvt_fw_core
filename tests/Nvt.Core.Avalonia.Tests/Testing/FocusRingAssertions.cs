// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Testing;

/// <summary>Checks the exterior keyboard focus adorner's brush and geometry.</summary>
internal static class FocusRingAssertions
{
    internal static IEnumerable<Border> Rings(Control owner) =>
        AdornerLayer.GetAdornerLayer(owner)!.Children.OfType<Border>()
            .Where(ring => AdornerLayer.GetAdornedElement(ring) == owner);

    internal static Border AssertRing(Control owner, Color color, CornerRadius radius, double thickness = 2)
    {
        Border ring = Assert.Single(Rings(owner));
        Assert.Equal(color, Assert.IsAssignableFrom<ISolidColorBrush>(ring.BorderBrush).Color);
        Assert.Equal(new Thickness(thickness), ring.BorderThickness);
        Assert.Equal(new Thickness(-4), ring.Margin);
        Assert.Equal(radius, ring.CornerRadius);
        Assert.False(ring.IsHitTestVisible);
        Assert.False(AdornerLayer.GetIsClipEnabled(ring));
        Assert.Equal(owner.Bounds.Width + 8, ring.Bounds.Width, 5);
        Assert.Equal(owner.Bounds.Height + 8, ring.Bounds.Height, 5);
        return ring;
    }
}
