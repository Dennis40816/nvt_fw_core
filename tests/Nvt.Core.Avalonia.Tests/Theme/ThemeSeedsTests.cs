// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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
    /// <summary>Every classified alias agrees with its target, including aliases to fixed or derived brushes.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AllTokenAliasesKeepTheirTargetsFamily(bool dark)
    {
        using var scope = new AccentSelectionScope("NFC", dark);
        Window host = scope.Show(new Border());
        var pending = new Queue<string>(["ThemeTokens"]);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var conflicts = new List<string>();
        while (pending.TryDequeue(out string? name))
        {
            if (!visited.Add(name)) continue;
            using Stream stream = typeof(ThemeSeedsTests).Assembly.GetManifestResourceStream(
                $"Nvt.Core.Avalonia.Tests.Theme.Source.{name}.xml")!;
            XDocument source = XDocument.Load(stream);
            foreach (XElement include in source.Descendants(ThemeContractTests.Presentation + "ResourceInclude"))
                pending.Enqueue(System.IO.Path.GetFileNameWithoutExtension(include.Attribute("Source")!.Value));
            foreach (XElement alias in source.Descendants(ThemeContractTests.Presentation + "StaticResource"))
            {
                string? variant = alias.Ancestors(ThemeContractTests.Presentation + "ResourceDictionary")
                    .Select(element => element.Attribute(ThemeContractTests.Xaml + "Key")?.Value).FirstOrDefault(key => key is "Light" or "Dark");
                if (variant != null && variant != (dark ? "Dark" : "Light")) continue;
                string key = alias.Attribute(ThemeContractTests.Xaml + "Key")!.Value;
                string target = alias.Attribute("ResourceKey")!.Value;
                Assert.True(host.TryFindResource(key, host.ActualThemeVariant, out object? value));
                Assert.True(host.TryFindResource(target, host.ActualThemeVariant, out object? original));
                Assert.Same(original, value);
                if (value is SolidColorBrush && ThemeSeeds.Family(key) is { } family && family != ThemeSeeds.Family(target))
                    conflicts.Add($"{key} ({family}) aliases {target} ({ThemeSeeds.Family(target) ?? "fixed/derived"})");
            }
        }
        Assert.Empty(conflicts);
    }

    /// <summary>Error aliases follow Danger alone; a Neutral seed cannot recolor fixed control focus.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ErrorAndFocusAliasesFollowTheirOwners(bool dark)
    {
        using var scope = new AccentSelectionScope("NFC", dark);
        var app = Application.Current!;
        foreach (var dictionary in app.Resources.ThemeDictionaries.Values.Cast<ResourceDictionary>()) dictionary.Clear();
        Window host = scope.Show(new Border());
        Color error = ResourceColor(host, "NfcDangerBorderBrush");
        Color focus = ResourceColor(host, "Nvt.Controls.FocusBrush");
        foreach (ThemeSeeds seeds in new ThemeSeeds[]
        {
            new() { LightDanger = Colors.Teal, DarkDanger = Colors.Teal },
            new() { LightNeutral = Colors.Teal, DarkNeutral = Colors.Teal },
        })
        {
            app.Resources.MergedDictionaries.Add(seeds);
            Flush(host);
            Color actual = ResourceColor(host, "NfcDangerBorderBrush");
            Assert.Equal(seeds.LightDanger.HasValue, actual != error);
            Assert.Equal(actual, ResourceColor(host, "Nvt.Input.Inline.ErrorBorderBrush"));
            Assert.Equal(focus, ResourceColor(host, "Nvt.Controls.FocusBrush"));
            Assert.Equal(focus, ResourceColor(host, "Nvt.Input.Inline.FocusBrush"));
            app.Resources.MergedDictionaries.Remove(seeds);
        }
    }

    /// <summary>A translucent accent seed is used opaque, so the contrast floors hold for what is shown.</summary>
    [AvaloniaFact]
    public void TranslucentAccentSeedIsUsedOpaque()
    {
        var seeds = new ThemeSeeds { LightAccent = Color.Parse("#CC1557E9") };
        Assert.True(seeds.TryGetResource("NfcAccentBrush", ThemeVariant.Light, out object? value));
        Assert.Equal(Color.Parse("#1557E9"), Assert.IsType<SolidColorBrush>(value).Color);
    }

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

    /// <summary>Demo and application seeds share the existing contrast guards and follow application and window switches.</summary>
    [AvaloniaTheory]
    [InlineData("Slate")]
    [InlineData("Earth")]
    [InlineData("NFC")]
    [InlineData("NFC+Neutral")]
    [InlineData("NFH")]
    [InlineData("NFH+Neutral")]
    [InlineData("NFU")]
    [InlineData("NFU+Neutral")]
    [InlineData("CoolGray")]
    [InlineData("PureGray")]
    [InlineData("WarmGray")]
    [InlineData("Yellow")]
    [InlineData("VeryDark")]
    [InlineData("Accent:#808080")]
    [InlineData("Accent:#F8FAFC")]
    [InlineData("Accent:#080B10")]
    [InlineData("Neutral:#808080")]
    [InlineData("Neutral:#F8FAFC")]
    [InlineData("Neutral:#080B10")]
    [InlineData("Danger:#808080")]
    [InlineData("Danger:#F8FAFC")]
    [InlineData("Danger:#080B10")]
    [InlineData("Success:#808080")]
    [InlineData("Success:#F8FAFC")]
    [InlineData("Success:#080B10")]
    [InlineData("Warning:#808080")]
    [InlineData("Warning:#F8FAFC")]
    [InlineData("Warning:#080B10")]
    public void DemoContrastOverridesAndVariants(string name)
    {
        using var scope = new AccentSelectionScope("NFC", false);
        var app = Application.Current!;
        foreach (var dictionary in app.Resources.ThemeDictionaries.Values.Cast<ResourceDictionary>()) dictionary.Clear();
        var demos = (ResourceDictionary)AvaloniaXamlLoader.Load(new Uri("avares://Nvt.Core.Avalonia.Tests/Theme/ThemeSeedsSample.axaml"));
        var seeds = SeedSet(demos, name);
        app.Resources.MergedDictionaries.Add(seeds);
        var danger = new ToggleButton { Classes = { "toggleSegment", "danger" }, IsChecked = true, Content = "Danger" };
        Window host = scope.Show(danger);
        foreach (bool dark in new[] { false, true, false })
        {
            host.RequestedThemeVariant = null;
            scope.SetVariant(dark);
            Color accent = ResourceColor(host, "NfcAccentBrush");
            Color original = (dark ? seeds.DarkAccent : seeds.LightAccent) ?? AccentSelectionScope.Palette("NFC", dark)["NfcAccentBrush"];
            Assert.Equal(original.A, accent.A);
            if ((name, dark) is ("Yellow", false) or ("VeryDark", true))
            {
                Assert.NotEqual(original, accent);
                Assert.NotEqual(AccentSelectionScope.Palette("NFC", dark)["NfcAccentBrush"], accent);
            }
            else if (!name.StartsWith("Accent:", StringComparison.Ordinal)) Assert.Equal(original, accent);
            scope.SetVariant(!dark);
            host.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
            Flush(host);
            Assert.Equal(accent, ResourceColor(host, "NfcAccentBrush"));
            var palette = ThemeSeeds.Colors(app.Resources.MergedDictionaries[0], host.ActualThemeVariant)
                .ToDictionary(entry => entry.Key, entry => ResourceColor(host, entry.Key), StringComparer.Ordinal);
            PaletteContrastTests.CheckPalette(palette, dark, name);
            InteractionContrastTests.CheckText(host);
            Assert.True(ShownColor.Contrast(ColorOf(danger.Foreground), ColorOf(danger.Background)) >= 4.5,
                $"{name} {host.ActualThemeVariant}: checked danger label {danger.Foreground} / {danger.Background}");
            ButtonToneTests.AssertBlends(host, dark);
        }
        app.Resources["NfcDangerTextBrush"] = Brushes.Magenta;
        Assert.Equal(Colors.Magenta, ResourceColor(host, "NfcDangerTextBrush"));
        ((IResourceDictionary)app.Resources.ThemeDictionaries[ThemeVariant.Dark])["NfcDangerTextBrush"] = Brushes.Cyan;
        app.Resources.Remove("NfcDangerTextBrush");
        host.RequestedThemeVariant = ThemeVariant.Dark;
        Assert.Equal(Colors.Cyan, ResourceColor(host, "NfcDangerTextBrush"));
    }

    private static ThemeSeeds SeedSet(ResourceDictionary demos, string name)
    {
        if (name is "Slate" or "Earth") return (ThemeSeeds)demos[name]!;
        var seeds = new ThemeSeeds();
        if (name.Split(':') is [string family, string color])
        {
            foreach (string variant in new[] { "Light", "Dark" })
                typeof(ThemeSeeds).GetProperty(variant + family)!.SetValue(seeds, Color.Parse(color));
            return seeds;
        }
        if (name.StartsWith("NF", StringComparison.Ordinal))
        {
            string tool = name[..3];
            seeds.LightAccent = AccentSelectionScope.Palette(tool, false)["NfcAccentBrush"];
            seeds.DarkAccent = AccentSelectionScope.Palette(tool, true)["NfcAccentBrush"];
        }
        if (name.EndsWith("+Neutral", StringComparison.Ordinal) || name == "CoolGray")
        {
            var slate = (ThemeSeeds)demos["Slate"]!;
            seeds.LightNeutral = slate.LightNeutral;
            seeds.DarkNeutral = slate.DarkNeutral;
        }
        if (name == "WarmGray")
        {
            var earth = (ThemeSeeds)demos["Earth"]!;
            seeds.LightNeutral = earth.LightNeutral;
            seeds.DarkNeutral = earth.DarkNeutral;
        }
        if (name == "PureGray") seeds.LightNeutral = seeds.DarkNeutral = Colors.Gray;
        if (name == "Yellow") seeds.LightAccent = seeds.DarkAccent = Color.Parse("#FACC15");
        if (name == "VeryDark") seeds.LightAccent = seeds.DarkAccent = Color.Parse("#172554");
        return seeds;
    }

    private static bool Fixed(string key) => key.StartsWith("NfcInfo", StringComparison.Ordinal) ||
        key is "Nvt.Focus.RingBrush" or "Nvt.Focus.DangerRingBrush" or "Nvt.Controls.FocusBrush" or "Nvt.Button.PrimaryLabelBrush" or
            "Nvt.Toggle.KnobBrush" or "Nvt.Toggle.TransparentBrush" or "Nvt.Divider.TransparentBrush" or
            // Read only by the neutral Dark palette, whose selected greys are fixed.
            "Nvt.Controls.ToggledPointerOverFillBrush" or "Nvt.Controls.ToggledPressedFillBrush" or
            "Nvt.Controls.SegmentTrackBrush" or "Nvt.Controls.SegmentHoverFillBrush";
}
