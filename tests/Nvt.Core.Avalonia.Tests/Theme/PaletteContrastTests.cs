// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Nvt.Core.Avalonia.Theme;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Checks the approved sRGB contrast floors against compiled Core tokens and all three accents.</summary>
public sealed class PaletteContrastTests
{
    private static readonly string[] _neutralSurfaces =
    [
        "NfcAppBackgroundBrush", "NfcSurfaceBrush", "NfcSurfaceSubtleBrush",
        "NfcSelectionSurfaceBrush", "NfcSecondaryActionPressedBrush",
    ];

    private static readonly string[] _accentSurfaces = ["NfcAccentSurfaceBrush", "NfcAccentSurfaceSubtleBrush"];
    private static readonly string[] _bodyText = ["NfcTextStrongBrush", "NfcTextBrush", "NfcTextSecondaryBrush"];
    private static readonly string[] _focusRings = ["Nvt.Focus.RingBrush", "Nvt.Focus.DangerRingBrush"];
    private static readonly string[] _accentText = ["NfcAccentBrush", "NfcAccentStrongBrush"];
    // The opaque colours a checked surface can lie on. A translucent token is painted over each before measuring.
    private static readonly string[] _backdrops = ["NfcAppBackgroundBrush", "NfcSurfaceBrush"];
    private static readonly string[] _semanticText =
    [
        "NfcDangerTextBrush", "NfcWarningTextBrush", "NfcSuccessTextBrush", "NfcInfoTextBrush",
    ];

    /// <summary>Ports every informational, disabled, border, ring, semantic and accent floor without exceptions.</summary>
    [AvaloniaTheory]
    [InlineData("NFC", false, "#1557E9", "#1148BE", "#EFF3FD", "#F7F9FE")]
    [InlineData("NFC", true, "#5FA5FA", "#8FBFFB", "#1A2940", "#162034")]
    [InlineData("NFH", false, "#2967A9", "#225489", "#F0F4F9", "#F8FAFC")]
    [InlineData("NFH", true, "#53A6FF", "#86C0FF", "#192941", "#152134")]
    [InlineData("NFU", false, "#4A6F00", "#3D5B00", "#F2F5ED", "#F9FAF6")]
    [InlineData("NFU", true, "#82B11A", "#97CD1E", "#1F2A25", "#182126")]
    [InlineData("NFC", true, "#5FA5FA", "#8FBFFB", "#1A2533", "#161C26", true)]
    [InlineData("NFH", true, "#53A6FF", "#86C0FF", "#192941", "#152134", true)]
    [InlineData("NFU", true, "#82B11A", "#97CD1E", "#1F2A25", "#182126", true)]
    [InlineData("NFH near-white", true, "#F2EFE6", "#FFFDF6", "#2C2D31", "#1F2024", true)]
    public void AllToolAccentsMeetSharedContrastFloors(string tool, bool dark, string accent,
        string strong, string surface, string subtle, bool neutral = false)
    {
        var host = new Window { RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light };
        try
        {
            var uri = new Uri("avares://Nvt.Core.Avalonia/Theme/ThemeTokens.axaml");
            var tokens = new ResourceInclude(uri) { Source = uri };
            var dictionary = Assert.IsType<ResourceDictionary>(tokens.Loaded);
            if (neutral)
            {
                // The window holds the tokens and the neutral palette, so derived brushes follow the neutral surfaces.
                host.Resources.MergedDictionaries.Add(tokens);
                ThemeDarkPalettes.SetDarkPalette(host.Resources, ThemeDarkPalette.Neutral);
            }
            Assert.True(dictionary.ThemeDictionaries.TryGetValue(host.ActualThemeVariant, out var themed));
            var theme = Assert.IsType<ResourceDictionary>(themed);
            var palette = ThemeSeeds.Colors(theme, host.ActualThemeVariant)
                .ToDictionary(entry => entry.Key, entry => ReadColor(host, entry.Key), StringComparer.Ordinal);
            ApplyAccentOverrides(palette, tool, accent, strong, surface, subtle);

            CheckPalette(palette, dark, tool);
            // NFH needs the text floor, not only the 3:1 disabled floor, for disabled text on the neutral page surface.
            if (neutral) Assert.InRange(ShownColor.Contrast(palette["NfcTextDisabledBrush"], palette["NfcSurfaceBrush"]), 4.5, 21);
        }
        finally { host.Close(); }
    }

    internal static void CheckPalette(Dictionary<string, Color> palette, bool dark, string tool)
    {
        string[] commonSurfaces = [.. palette.Keys.Where(key => !key.StartsWith("NfcAccent", StringComparison.Ordinal) &&
            (key.Contains("Surface", StringComparison.Ordinal) || key is "NfcAppBackgroundBrush" or "NfcSecondaryActionPressedBrush"))];
        foreach (string background in commonSurfaces.Concat(_accentSurfaces))
        {
            foreach (string foreground in _bodyText) Check("body/secondary", foreground, background, 4.5);
            Check("muted/placeholder", "NfcTextMutedBrush", background, 4.5);
            Check("disabled", "NfcTextDisabledBrush", background, 3);
            Check("input border", "NfcBorderBrush", background, 3);
            foreach (string ring in _focusRings) Check("focus ring", ring, background, 3);
        }

        foreach (string foreground in _accentText)
        {
            foreach (string background in _neutralSurfaces.Concat(_accentSurfaces))
                Check("accent text", foreground, background, 4.5);
            Check("filled label", dark ? "NfcAppBackgroundBrush" : "NfcSurfaceBrush", foreground, 4.5);
        }

        foreach (string background in _neutralSurfaces)
        {
            foreach (string foreground in _semanticText) Check("semantic text", foreground, background, 4.5);
            Check("history lines and nodes", "NfcTextSecondaryBrush", background, 3);
            Check("scroll thumb", "NfcTextDisabledBrush", background, 3);
            Check("scroll thumb hover", "NfcTextMutedBrush", background, 3);
        }

        // Semantic family markers carry information and use the same 4.5:1 floor.
        foreach (string foreground in palette.Keys.Where(key => key.StartsWith("NfcSuccess", StringComparison.Ordinal) &&
            (key.Contains("Text", StringComparison.Ordinal) || key.Contains("Accent", StringComparison.Ordinal) || key.Contains("Emphasis", StringComparison.Ordinal))))
            Check("semantic text", foreground, "NfcSuccessSurfaceBrush", 4.5);
        Check("semantic text", "NfcInfoTextBrush", "NfcInfoSurfaceStrongBrush", 4.5);
        foreach (string foreground in palette.Keys.Where(key => key.StartsWith("NfcWarning", StringComparison.Ordinal) &&
            (key.Contains("Text", StringComparison.Ordinal) || key.Contains("Accent", StringComparison.Ordinal))))
        {
            Check("semantic text", foreground, "NfcWarningSurfaceBrush", 4.5);
            Check("semantic text", foreground, "NfcCautionSurfaceBrush", 4.5);
        }
        Check("semantic text", "NfcCautionTextBrush", "NfcCautionSurfaceBrush", 4.5);
        foreach (string background in commonSurfaces.Where(key => key.StartsWith("NfcDanger", StringComparison.Ordinal) || key == "NfcCriticalSurfaceBrush"))
        {
            Check("semantic text", "NfcDangerTextBrush", background, 4.5);
            Check("semantic text", "NfcDangerTextStrongBrush", background, 4.5);
        }

        void Check(string group, string foreground, string background, double floor)
        {
            foreach (string backdrop in _backdrops)
            {
                double ratio = ShownColor.PairRatio(palette[foreground], palette[background], palette[backdrop]);
                Assert.True(ratio + 1e-12 >= floor,
                    $"{tool} {(dark ? "Dark" : "Light")} {group}: {foreground}/{background} over {backdrop} = {ratio:F6}:1, floor {floor}:1 ({palette[foreground]} / {palette[background]})");
            }
        }
    }

    private static void ApplyAccentOverrides(Dictionary<string, Color> palette, string tool, string accent,
        string strong, string surface, string subtle)
    {
        var overrides = new Dictionary<string, Color>(StringComparer.Ordinal)
        {
            ["NfcAccentBrush"] = Color.Parse(accent),
            ["NfcAccentStrongBrush"] = Color.Parse(strong),
            ["NfcAccentSurfaceBrush"] = Color.Parse(surface),
            ["NfcAccentSurfaceSubtleBrush"] = Color.Parse(subtle),
            ["NfcAccentBorderBrush"] = Color.Parse(accent),
            ["NfcAccentBorderStrongBrush"] = Color.Parse(strong),
            ["NfcAccentBorderLightBrush"] = Color.Parse(accent),
        };
        foreach ((string key, Color value) in overrides)
        {
            if (tool == "NFC") Assert.Equal(value, palette[key]);
            palette[key] = value;
        }
    }

    // The brush opacity is folded into the alpha, so a translucent brush is never measured as opaque.
    private static Color ReadColor(Control host, string key)
    {
        Assert.True(host.TryFindResource(key, host.ActualThemeVariant, out object? value), key);
        var brush = Assert.IsAssignableFrom<ISolidColorBrush>(value);
        Color color = brush.Color;
        return Color.FromArgb((byte)Math.Round(color.A * brush.Opacity, MidpointRounding.AwayFromZero), color.R, color.G, color.B);
    }
}
