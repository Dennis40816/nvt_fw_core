// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Nvt.Core.Avalonia.Theme;
using Xunit;
using static Nvt.Core.Avalonia.Tests.Toggle.ToggleTestHost;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Checks compiled token membership, seed isolation, variant lookup and the shared contrast tables.</summary>
[Collection(nameof(RestFillIsolation))]
public sealed class ThemeSeedsTests
{
    /// <summary>No seed changes any color; each individual seed changes only its own non-derived family and aliases.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultsMembershipAndIndividualFamilies(bool dark)
    {
        using var scope = new AccentSelectionScope("NFC", dark);
        var app = Application.Current!;
        foreach (var dictionary in app.Resources.ThemeDictionaries.Values.Cast<ResourceDictionary>()) dictionary.Clear();
        Window host = scope.Show(new Border());
        ThemeVariant variant = host.ActualThemeVariant;
        var colors = ThemeSeeds.Colors(app.Resources.MergedDictionaries[0], variant).ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
        var baseline = colors.ToDictionary(entry => entry.Key, entry => ResourceColor(host, entry.Key), StringComparer.Ordinal);
        var empty = new ThemeSeeds();
        app.Resources.MergedDictionaries.Add(empty);
        Assert.False(empty.HasResources);
        foreach ((string key, Color color) in baseline)
        {
            Assert.False(empty.TryGetResource(key, variant, out _));
            Assert.Equal(color, ResourceColor(host, key));
        }
        app.Resources.MergedDictionaries.Remove(empty);
        var classified = new HashSet<SolidColorBrush>(colors.Where(entry => ThemeSeeds.Family(entry.Key) != null || Fixed(entry.Key))
            .Select(entry => entry.Value), ReferenceEqualityComparer.Instance);
        for (int pass = 0; pass < colors.Count; pass++)
            foreach (SolidColorBrush brush in colors.Values)
                if (AccentBrush.GetFrom(brush) is SolidColorBrush from && classified.Contains(from) &&
                    (AccentBrush.GetTo(brush) is not SolidColorBrush to || classified.Contains(to))) classified.Add(brush);
        foreach ((string key, SolidColorBrush brush) in colors) Assert.True(classified.Contains(brush), key);
        foreach ((string family, ThemeSeeds seeds) in new (string, ThemeSeeds)[]
        {
            ("Accent", new() { LightAccent = Colors.Teal, DarkAccent = Colors.Teal }),
            ("Neutral", new() { LightNeutral = Colors.Teal, DarkNeutral = Colors.Teal }),
            ("Danger", new() { LightDanger = Colors.Teal, DarkDanger = Colors.Teal }),
            ("Success", new() { LightSuccess = Colors.Teal, DarkSuccess = Colors.Teal }),
            ("Warning", new() { LightWarning = Colors.Teal, DarkWarning = Colors.Teal }),
        })
        {
            app.Resources.MergedDictionaries.Add(seeds);
            Flush(host);
            bool changed = false;
            foreach ((string key, SolidColorBrush brush) in colors.Where(entry => BindingOperations.GetBindingExpressionBase(entry.Value, AccentBrush.FromProperty) == null))
            {
                Color actual = ResourceColor(host, key);
                bool member = colors.Any(entry => ReferenceEquals(entry.Value, brush) && ThemeSeeds.Family(entry.Key) == family);
                if (member) { changed |= actual != baseline[key]; Assert.Equal(baseline[key].A, actual.A); }
                else Assert.Equal(baseline[key], actual);
            }
            Assert.True(changed, family);
            app.Resources.MergedDictionaries.Remove(seeds);
        }
    }

    /// <summary>Two demo palettes per variant share both existing contrast tables and follow application and window switches.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DemoContrastOverridesAndVariants(bool second)
    {
        using var scope = new AccentSelectionScope("NFC", false);
        var app = Application.Current!;
        foreach (var dictionary in app.Resources.ThemeDictionaries.Values.Cast<ResourceDictionary>()) dictionary.Clear();
        var demos = (ResourceDictionary)AvaloniaXamlLoader.Load(new Uri("avares://Nvt.Core.Avalonia.Tests/Theme/ThemeSeedsSample.axaml"));
        var seeds = (ThemeSeeds)demos[second ? "Earth" : "Slate"]!;
        app.Resources.MergedDictionaries.Add(seeds);
        Window host = scope.Show(new Border());
        foreach (bool dark in new[] { false, true, false })
        {
            host.RequestedThemeVariant = null;
            scope.SetVariant(dark);
            Assert.Equal(dark ? seeds.DarkAccent : seeds.LightAccent, ResourceColor(host, "NfcAccentBrush"));
            scope.SetVariant(!dark);
            host.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            Flush(host);
            Assert.Equal(dark ? seeds.DarkAccent : seeds.LightAccent, ResourceColor(host, "NfcAccentBrush"));
            var palette = ThemeSeeds.Colors(app.Resources.MergedDictionaries[0], host.ActualThemeVariant)
                .ToDictionary(entry => entry.Key, entry => ResourceColor(host, entry.Key), StringComparer.Ordinal);
            PaletteContrastTests.CheckPalette(palette, dark, second ? "Earth" : "Slate");
            InteractionContrastTests.CheckText(host);
            ButtonToneTests.AssertBlends(host, dark);
        }
        app.Resources["NfcDangerTextBrush"] = Brushes.Magenta;
        Assert.Equal(Colors.Magenta, ResourceColor(host, "NfcDangerTextBrush"));
        ((IResourceDictionary)app.Resources.ThemeDictionaries[ThemeVariant.Dark])["NfcDangerTextBrush"] = Brushes.Cyan;
        app.Resources.Remove("NfcDangerTextBrush");
        host.RequestedThemeVariant = ThemeVariant.Dark;
        Assert.Equal(Colors.Cyan, ResourceColor(host, "NfcDangerTextBrush"));
    }

    private static bool Fixed(string key) => key.StartsWith("NfcInfo", StringComparison.Ordinal) ||
        key is "Nvt.Focus.RingBrush" or "Nvt.Focus.DangerRingBrush" or "Nvt.Controls.FocusBrush" or "Nvt.Button.PrimaryLabelBrush" or
            "Nvt.Toggle.KnobBrush" or "Nvt.Toggle.TransparentBrush" or "Nvt.Divider.TransparentBrush";
}
