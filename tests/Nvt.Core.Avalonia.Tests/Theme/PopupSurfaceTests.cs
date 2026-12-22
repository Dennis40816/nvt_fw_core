// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Xunit;
using static Nvt.Core.Avalonia.Tests.ListMenu.ListMenuTestHost;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Exercises the actual Fluent popup with host-owned and Core surface resources.</summary>
public sealed class PopupSurfaceTests
{
    /// <summary>Aliases paint the host brushes and update an already open popup on application theme changes.</summary>
    [AvaloniaTheory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    [InlineData(false, false, false, "menuflyout")]
    [InlineData(true, false, false, "menuflyout")]
    [InlineData(false, false, false, "contextmenu")]
    [InlineData(true, false, false, "contextmenu")]
    [InlineData(false, false, false, "flyout")]
    [InlineData(true, false, false, "flyout")]
    [InlineData(false, true, true, "menuflyout")]
    [InlineData(true, true, true, "menuflyout")]
    [InlineData(false, true, true, "contextmenu")]
    [InlineData(true, true, true, "contextmenu")]
    [InlineData(false, true, true, "flyout")]
    [InlineData(true, true, true, "flyout")]
    public void OpenPopupFollowsApplicationBrushes(bool dark, bool coreTokens, bool listStyles, string kind = "combobox")
    {
        using var host = new PopupSurfaceTestHost(dark, coreTokens, listStyles, kind: kind);
        Border border = host.Open();
        foreach (bool nextDark in new[] { dark, !dark, dark })
        {
            Application.Current!.RequestedThemeVariant = nextDark ? ThemeVariant.Dark : ThemeVariant.Light;
            Flush(host.Window);
            Assert.Equal(nextDark ? ThemeVariant.Dark : ThemeVariant.Light, border.ActualThemeVariant);
            Assert.True(host.IsOpen);
            Assert.True(border.IsEffectivelyVisible);
            Assert.True(border.Bounds.Width > 0 && border.Bounds.Height > 0);
            Assert.True(border.BorderThickness.Top > 0);
            Assert.True(host.Window.TryFindResource("NfcSurfaceBrush", border.ActualThemeVariant, out object? surface));
            Assert.True(host.Window.TryFindResource("NfcBorderBrush", border.ActualThemeVariant, out object? outline));
            Assert.IsAssignableFrom<IBrush>(surface);
            Assert.IsAssignableFrom<IBrush>(outline);
            Assert.Same(surface, border.Background);
            Assert.Same(outline, border.BorderBrush);
        }
    }

    /// <summary>Distinct key overrides identify the resources the Fluent templates actually paint.</summary>
    [AvaloniaTheory]
    [InlineData("combobox", "ComboBoxDropDownBackground", "ComboBoxDropDownBorderBrush")]
    [InlineData("menuflyout", "MenuFlyoutPresenterBackground", "MenuFlyoutPresenterBorderBrush")]
    [InlineData("contextmenu", "MenuFlyoutPresenterBackground", "MenuFlyoutPresenterBorderBrush")]
    [InlineData("flyout", "FlyoutPresenterBackground", "FlyoutBorderThemeBrush")]
    public void FluentTemplatePaintsExpectedKeys(string kind, string backgroundKey, string borderKey)
    {
        using var host = new PopupSurfaceTestHost(false, coreTokens: false, listStyles: false, aliases: false, kind: kind);
        var fill = new SolidColorBrush(Colors.Magenta);
        var outline = new SolidColorBrush(Colors.Cyan);
        Application.Current!.Resources[backgroundKey] = fill;
        Application.Current.Resources[borderKey] = outline;
        Border border = host.Open();
        Assert.Same(fill, border.Background);
        Assert.Same(outline, border.BorderBrush);
    }

    /// <summary>The Fluent text and hover brushes measured by the contrast tables reach the rendered text.</summary>
    [AvaloniaTheory]
    [InlineData(false, "menuflyout")]
    [InlineData(true, "menuflyout")]
    [InlineData(false, "contextmenu")]
    [InlineData(true, "contextmenu")]
    [InlineData(false, "flyout")]
    [InlineData(true, "flyout")]
    public void FluentTextUsesContrastGuardKeys(bool dark, string kind)
    {
        using var host = new PopupSurfaceTestHost(dark, coreTokens: true, listStyles: false, kind: kind);
        Border border = host.Open();
        var text = Assert.Single(border.GetVisualDescendants().OfType<TextBlock>(),
            item => item.Text == (kind == "flyout" ? "Panel settings" : "Open sample document"));
        string key = kind == "flyout" ? "SystemControlForegroundBaseHighBrush" : "MenuFlyoutItemForeground";
        Assert.True(host.Window.TryFindResource(key, text.ActualThemeVariant, out object? foreground), key);
        Assert.Equal(ColorOf(Assert.IsAssignableFrom<IBrush>(foreground)), ColorOf(text.Foreground));
        if (kind == "flyout") return;
        MenuItem menuItem = Assert.Single(text.GetVisualAncestors().OfType<MenuItem>());
        Freeze(menuItem);
        SetState(menuItem, new("Hovered", Hover: true));
        Flush(host.Window);
        Assert.True(host.Window.TryFindResource("MenuFlyoutItemForegroundPointerOver", text.ActualThemeVariant, out foreground));
        Assert.Equal(ColorOf(Assert.IsAssignableFrom<IBrush>(foreground)), ColorOf(text.Foreground));
        Border row = Part(menuItem, "PART_LayoutRoot");
        Assert.True(host.Window.TryFindResource("MenuFlyoutItemBackgroundPointerOver", text.ActualThemeVariant, out object? fill));
        Assert.Same(fill, row.Background);
    }
}
