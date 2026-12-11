// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Nvt.Core.Hosting;
using Xunit;
using static Nvt.Core.Avalonia.Tests.ListMenu.ListMenuTestHost;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Exports real open Fluent popups on the application surface with synthetic English rows.</summary>
public sealed class PopupSurfaceRenderer(ITestOutputHelper output)
{
    /// <summary>Checks each popup and writes PNGs only when NVT_POPUP_IMAGES_DIR is set.</summary>
    [AvaloniaFact]
    public void RenderOpenPopups()
    {
        string? destination = HostEnvironment.GetVariable("NVT_POPUP_IMAGES_DIR");
        foreach ((string kind, string mode) in new[]
        {
            ("combobox", "before"), ("combobox", "after"), ("combobox", "listrows-after"),
            ("menuflyout", "before"), ("menuflyout", "after"), ("flyout", "before"), ("flyout", "after"),
        })
            foreach (bool dark in new[] { false, true })
            {
                using var host = new PopupSurfaceTestHost(dark, coreTokens: true,
                    listStyles: mode == "listrows-after", aliases: mode != "before", kind: kind);
                Border border = host.Open();
                Freeze(border);
                if (kind == "combobox")
                {
                    var selected = Assert.IsType<ComboBoxItem>(host.Combo.ContainerFromIndex(1));
                    var hovered = Assert.IsType<ComboBoxItem>(host.Combo.ContainerFromIndex(2));
                    SetState(selected, new("Selected", Selected: true));
                    SetState(hovered, new("Hovered", Hover: true));
                    Flush(host.Window);
                    Assert.True(selected.IsSelected);
                    Assert.Contains(":pointerover", hovered.Classes);
                }
                Assert.True(border.IsEffectivelyVisible);
                Point origin = border.TranslatePoint(default, host.Window)!.Value;
                Assert.InRange(origin.X, 0, host.Window.Width - border.Bounds.Width);
                Assert.InRange(origin.Y, 0, host.Window.Height - border.Bounds.Height);
                using var frame = host.Window.CaptureRenderedFrame();
                Assert.NotNull(frame);
                Assert.Equal(new PixelSize(560, 360), frame.PixelSize);
                Assert.Equal(new Vector(96, 96), frame.Dpi);
                if (string.IsNullOrWhiteSpace(destination)) continue;
                Directory.CreateDirectory(destination);
                string file = $"{kind}-{mode}-{(dark ? "dark" : "light")}.png";
                frame.Save(Path.Combine(destination, file), PngBitmapEncoderOptions.Default);
                output.WriteLine($"{file}: {frame.PixelSize}");
            }
    }
}
