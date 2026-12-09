// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Nvt.Core.Theming;
using Xunit;
using static Nvt.Core.Avalonia.Tests.Toggle.ToggleTestHost;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Checks the accent seed defaults, override precedence and live updates.</summary>
[Collection(nameof(RestFillIsolation))]
public sealed class AccentSeedTests(ITestOutputHelper output)
{
    /// <summary>All fourteen defaults remain within one channel step of the approved palette.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultDifferenceTable(bool dark)
    {
        using var scope = new AccentSelectionScope("NFC", dark);
        foreach (var dictionary in Application.Current!.Resources.ThemeDictionaries.Values.Cast<ResourceDictionary>()) dictionary.Clear();
        var consumer = new Border();
        scope.Show(consumer);
        foreach (var (key, expected) in AccentSelectionScope.Palette("NFC", dark))
        {
            Color actual = ResourceColor(consumer, key);
            int[] differences = [Math.Abs(actual.A - expected.A), Math.Abs(actual.R - expected.R),
                Math.Abs(actual.G - expected.G), Math.Abs(actual.B - expected.B)];
            output.WriteLine($"{(dark ? "Dark" : "Light")} {key}: {expected} -> {actual}; max delta {differences.Max()}/255");
            Assert.All(differences, difference => Assert.InRange(difference, 0, 1));
        }
    }

    /// <summary>A window whose variant differs from the application keeps the defaults of its own variant.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void WindowVariantKeepsItsOwnDefaults(bool dark)
    {
        using var scope = new AccentSelectionScope("NFC", !dark);
        foreach (var dictionary in Application.Current!.Resources.ThemeDictionaries.Values.Cast<ResourceDictionary>()) dictionary.Clear();
        var consumer = new Border();
        Window host = scope.Show(consumer);
        host.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        Flush(host);
        foreach (var (key, expected) in AccentSelectionScope.Palette("NFC", dark))
            Assert.Equal(expected, ResourceColor(consumer, key));
    }

    /// <summary>A partial application override wins while both variants follow seed replacement and mutation.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PartialOverrideAndRuntimeSeedChanges(bool flat)
    {
        using var scope = new AccentSelectionScope("NFC", false, flat);
        var app = Application.Current!;
        IResourceDictionary[] dictionaries = flat ? [app.Resources] : [.. app.Resources.ThemeDictionaries.Values.Cast<IResourceDictionary>()];
        foreach (var dictionary in dictionaries)
        {
            foreach (string key in AccentSelectionScope.Palette("NFC", false).Keys)
                if (key != "NfcAccentBrush") dictionary.Remove(key);
            dictionary["NfcAccentBrush"] = Brushes.Teal;
            dictionary["NfcAccentBorderStrongBrush"] = Brushes.Magenta;
        }
        var consumer = new Border();
        Window host = scope.Show(consumer);
        foreach (bool dark in new[] { false, true, false })
        {
            scope.SetVariant(dark);
            IResourceDictionary dictionary = flat ? app.Resources : (IResourceDictionary)app.Resources.ThemeDictionaries[dark ? ThemeVariant.Dark : ThemeVariant.Light];
            var accent = new SolidColorBrush(Colors.Teal);
            dictionary["NfcAccentBrush"] = accent;
            foreach (Color seed in new[] { Colors.Teal, Colors.White, Colors.Black, Colors.Yellow })
            {
                accent.Color = seed;
                Flush(host);
                Color Actual(string role) => ResourceColor(consumer, $"NfcAccent{role}Brush");
                uint surface = ResourceColor(consumer, "NfcSurfaceBrush").ToUInt32();
                uint fill = ColorMix.Blend(surface, seed.ToUInt32(), dark ? 0.12 : 0.07);
                uint subtle = ColorMix.Blend(surface, seed.ToUInt32(), dark ? 0.06 : 0.034);
                uint strong = ColorContrast.EnsureRatio(ColorMix.Blend(seed.ToUInt32(),
                    (dark ? Colors.White : Colors.Black).ToUInt32(), dark ? 0.30 : 0.18), fill, 4.5);
                Assert.Equal(seed, Actual(""));
                Assert.Equal(Color.FromUInt32(fill), Actual("Surface"));
                Assert.Equal(Color.FromUInt32(subtle), Actual("SurfaceSubtle"));
                Assert.Equal(Color.FromUInt32(strong), Actual("Strong"));
                Assert.Equal(Color.FromUInt32(ColorContrast.EnsureRatio(seed.ToUInt32(), fill, 3)), Actual("Border"));
                Assert.Equal(Color.FromUInt32(ColorContrast.EnsureRatio(seed.ToUInt32(), surface, 3)), Actual("BorderLight"));
                Assert.Equal(Colors.Magenta, Actual("BorderStrong"));
                Assert.True(ColorContrast.Ratio(strong, fill) >= 4.5);
            }
        }
    }
}
