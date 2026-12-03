// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;
using Nvt.Core.Avalonia.Tests.Forms;
using Nvt.Core.Avalonia.Tests.ListMenu;
using Nvt.Core.Avalonia.Theme;
using Nvt.Core.Hosting;
using Xunit;
using static Nvt.Core.Avalonia.Tests.Toggle.ToggleTestHost;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Exports seed comparisons and always proves that an empty provider preserves every pixel.</summary>
/// <param name="output">Receives image names and dimensions.</param>
[Collection(nameof(RestFillIsolation))]
public sealed class ThemeSeedsRenderer(ITestOutputHelper output)
{
    /// <summary>Compares raw pixels independently of the optional PNG export.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RenderSeedsAndProveEmptyProviderHasZeroDifference(bool dark)
    {
        using var scope = new AccentSelectionScope("NFC", dark);
        var resources = Application.Current!.Resources;
        foreach (var dictionary in resources.ThemeDictionaries.Values.Cast<ResourceDictionary>()) dictionary.Clear();
        var demos = (ResourceDictionary)AvaloniaXamlLoader.Load(new Uri("avares://Nvt.Core.Avalonia.Tests/Theme/ThemeSeedsSample.axaml"));
        string? destination = HostEnvironment.GetVariable("NVT_THEME_SEEDS_IMAGES_DIR");
        byte[]? baseline = null;
        foreach (string name in new[] { "Default", "Empty", "Slate", "Earth" })
        {
            ThemeSeeds? seeds = name == "Default" ? null : name == "Empty" ? new ThemeSeeds() : (ThemeSeeds)demos[name]!;
            if (seeds != null) resources.MergedDictionaries.Add(seeds);
            try
            {
                StackPanel page = Page(name == "Empty" ? "Default" : name, dark);
                Window host = scope.Show(SharedRoleHost.Surface(page));
                host.Width = 1200;
                host.Height = 1400;
                Flush(host);
                host.Height = Math.Ceiling(page.DesiredSize.Height + 32);
                Restore(page);
                foreach (Button button in page.GetVisualDescendants().OfType<Button>())
                    if (button.Tag is ItemState state) SharedRoleHost.SetState(button, state);
                Flush(host);
                Assert.All(page.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible && c.Bounds.Width > 0 && c.Bounds.Height > 0), control =>
                {
                    Point point = control.TranslatePoint(default, host)!.Value;
                    Assert.True(point.X >= 0 && point.Y >= 0 && point.X + control.Bounds.Width <= host.Width + 1 &&
                        point.Y + control.Bounds.Height <= host.Height + 1, $"{name}/{control}: {point}, {control.Bounds}");
                });
                using var frame = host.CaptureRenderedFrame();
                Assert.NotNull(frame);
                Assert.Equal(1, host.RenderScaling);
                Assert.Equal(1200, frame.PixelSize.Width);
                Assert.Equal(PixelFormat.Rgba8888, frame.Format);
                foreach (Button button in page.GetVisualDescendants().OfType<Button>().Where(b => b.Tag is ItemState))
                    Assert.Equal(ResourceColor(button, $"Nvt.Button.{ButtonTone.GetTone(button)}.{(((ItemState)button.Tag!).Pressed ? "PressedFillBrush" : "RestBrush")}"), ColorOf(button.Background));
                byte[] pixels = Pixels(frame);
                if (name == "Default") baseline = pixels;
                else if (name == "Empty") Assert.Equal(baseline, pixels);
                if (name != "Empty" && !string.IsNullOrWhiteSpace(destination))
                {
                    Directory.CreateDirectory(destination);
                    string file = $"theme-seeds-{name.ToLowerInvariant()}-{(dark ? "dark" : "light")}.png";
                    frame.Save(System.IO.Path.Combine(destination, file), PngBitmapEncoderOptions.Default);
                    output.WriteLine($"{file}: {frame.PixelSize}");
                }
                host.Close();
            }
            finally { if (seeds != null) resources.MergedDictionaries.Remove(seeds); }
        }
    }

    private static StackPanel Page(string name, bool dark)
    {
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        foreach (ButtonToneKind tone in new[] { ButtonToneKind.Accent, ButtonToneKind.Neutral, ButtonToneKind.Danger })
            foreach (bool pressed in new[] { false, true })
            {
                var button = new Button { Content = pressed ? $"{tone} / pressed" : tone.ToString(), Classes = { "actionNeutral" },
                    Tag = new ItemState("Tone", Hover: pressed, Pressed: pressed) };
                ButtonTone.SetTone(button, tone);
                buttons.Children.Add(button);
            }
        buttons.Children.Add(Sample("toggleSoft", new("Selected", Checked: true), "Selected"));
        buttons.Children.Add(Sample("toggleSoft", new("Pressed", Hover: true, Pressed: true), "Pressed"));
        var statuses = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        foreach (string family in new[] { "Accent", "Neutral", "Danger", "Success", "Warning", "Info" })
        {
            var text = new TextBlock { Text = family, Classes = { "body" } };
            string foreground = family == "Neutral" ? "NfcTextBrush" : family == "Accent" ? "NfcAccentBrush" : $"Nfc{family}TextBrush";
            string background = family is "Neutral" or "Info" ? "NfcSurfaceSubtleBrush" : $"Nfc{family}SurfaceBrush";
            text.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension(foreground));
            var status = new Border { Padding = new Thickness(16, 12), Child = text };
            status.Bind(Border.BackgroundProperty, new DynamicResourceExtension(background));
            statuses.Children.Add(status);
        }
        return new StackPanel
        {
            Margin = new Thickness(16), Spacing = 20,
            Children =
            {
                RedesignSheets.Label($"CORE / THEME SEEDS / {name.ToUpperInvariant()} / {(dark ? "DARK" : "LIGHT")}", 24),
                FormSheets.TextSection(), RedesignSheets.Label("BUTTON TONES / SELECTED AND PRESSED", 16), buttons,
                RedesignSheets.Label("INPUT / NEUTRAL", 16), FormsTestHost.Sample("textbox", new("Rest")),
                RedesignSheets.Label("STATUS FAMILIES / INFO STAYS FIXED", 16), statuses,
            },
        };
    }

    private static byte[] Pixels(Bitmap frame)
    {
        var pixels = new byte[frame.PixelSize.Width * frame.PixelSize.Height * 4];
        var pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try { frame.CopyPixels(new PixelRect(frame.PixelSize), pinned.AddrOfPinnedObject(), pixels.Length, frame.PixelSize.Width * 4); }
        finally { pinned.Free(); }
        return pixels;
    }
}
