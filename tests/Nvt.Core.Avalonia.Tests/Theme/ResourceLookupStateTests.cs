// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Nvt.Core.Avalonia.Theme;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Checks fresh resource lookups after ordinary resource and brush edits.</summary>
public sealed class ResourceLookupStateTests
{
    /// <summary>A resource replacement is visible on the next lookup.</summary>
    [AvaloniaFact]
    public void ReplacedNumberIsVisibleOnNextLookup()
    {
        var owner = new Border();
        owner.Resources["Spacing"] = 3.0;
        Assert.Equal(3.0, UiResourceResolver.GetDouble(owner, "Spacing", -1));

        owner.Resources["Spacing"] = 7.5;

        Assert.Equal(7.5, UiResourceResolver.GetDouble(owner, "Spacing", -1));
    }

    /// <summary>Removing a local resource reveals the parent's value.</summary>
    [AvaloniaFact]
    public void RemovedLocalNumberRevealsParentResource()
    {
        var owner = new Border();
        var parent = new Border { Child = owner };
        parent.Resources["Spacing"] = 8.0;
        owner.Resources["Spacing"] = 3.0;
        Assert.Equal(3.0, UiResourceResolver.GetDouble(owner, "Spacing", -1));

        owner.Resources.Remove("Spacing");

        Assert.Equal(8.0, UiResourceResolver.GetDouble(owner, "Spacing", -1));
    }

    /// <summary>A found but incompatible local value shadows a compatible parent value.</summary>
    [AvaloniaFact]
    public void IncompatibleLocalNumberUsesFallback()
    {
        var owner = new Border();
        var parent = new Border { Child = owner };
        parent.Resources["Spacing"] = 8.0;
        owner.Resources["Spacing"] = "compact";

        double actual = UiResourceResolver.GetDouble(owner, "Spacing", -1);

        Assert.Equal(-1, actual);
    }

    /// <summary>Editing a mutable brush changes the color returned by the next lookup.</summary>
    [AvaloniaFact]
    public void ChangedBrushColorIsVisibleOnNextLookup()
    {
        var brush = new SolidColorBrush(Colors.Teal);
        var owner = new Border();
        owner.Resources["Accent"] = brush;
        Assert.True(UiResourceResolver.TryGetColor(owner, "Accent", out var before));
        Assert.Equal(Colors.Teal, before);

        brush.Color = Colors.Orange;

        Assert.True(UiResourceResolver.TryGetColor(owner, "Accent", out var after));
        Assert.Equal(Colors.Orange, after);
    }

    /// <summary>A caller's brush factory failure is preserved for the caller to handle.</summary>
    [AvaloniaFact]
    public void BrushFactoryFailureReachesCaller()
    {
        var owner = new Border();
        owner.Resources["Accent"] = Colors.Teal;
        var failure = new InvalidOperationException("Brush creation failed.");

        var actual = Assert.Throws<InvalidOperationException>(() => UiResourceResolver.GetBrush(
            owner, "Accent", Brushes.Black, _ => throw failure));

        Assert.Same(failure, actual);
    }
}
