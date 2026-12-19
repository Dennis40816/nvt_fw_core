// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Nvt.Core.Avalonia.Theme;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Checks caller resource precedence when a shape dictionary is replaced.</summary>
public sealed class ShapeResourcePrecedenceTests
{
    /// <summary>A later caller dictionary keeps precedence across shape changes.</summary>
    [AvaloniaFact]
    public void LaterOverrideSurvivesShapeReplacement()
    {
        var resources = new ResourceDictionary();
        ThemeShapes.SetShape(resources, ThemeShape.Square);
        resources.MergedDictionaries.Add(new ResourceDictionary
        {
            ["Nvt.Shape.ControlCornerRadius"] = new CornerRadius(12),
        });

        ThemeShapes.SetShape(resources, ThemeShape.Pill);

        Assert.True(resources.TryGetResource("Nvt.Shape.ControlCornerRadius", ThemeVariant.Light, out var actual));
        Assert.Equal(new CornerRadius(12), Assert.IsType<CornerRadius>(actual));
        Assert.True(resources.TryGetResource("Nvt.Progress.CornerRadius", ThemeVariant.Light, out var progress));
        Assert.Equal(new CornerRadius(999), Assert.IsType<CornerRadius>(progress));
    }
}
