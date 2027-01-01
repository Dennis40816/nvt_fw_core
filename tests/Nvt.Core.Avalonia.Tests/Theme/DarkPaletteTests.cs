// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Nvt.Core.Avalonia.Tests.Choice;
using Nvt.Core.Avalonia.Tests.Focus;
using Nvt.Core.Avalonia.Theme;
using Xunit;
using static Nvt.Core.Avalonia.Tests.ListMenu.ListMenuTestHost;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Proves that the neutral Dark palette is opt-in and reaches every alias of the colors it replaces.</summary>
[Collection(nameof(RestFillIsolation))]
public sealed class DarkPaletteTests
{
    private const string Neutral = "DarkPaletteNeutral";

    /// <summary>Rejects null resources and undefined values before mutating resources.</summary>
    [AvaloniaFact]
    public void InvalidArgumentsLeaveResourcesUntouched()
    {
        var resources = new ResourceDictionary();
        Assert.Throws<ArgumentNullException>(() => ThemeDarkPalettes.SetDarkPalette(null!, ThemeDarkPalette.Neutral));
        Assert.Throws<ArgumentOutOfRangeException>(() => ThemeDarkPalettes.SetDarkPalette(resources, (ThemeDarkPalette)42));
        Assert.Empty(resources.MergedDictionaries);
        Assert.Equal(ThemeDarkPalette.Navy, default(ThemeDarkPalette));
    }

    /// <summary>No Core file includes the neutral dictionary. Opting in leaves Light alone, and Navy restores every resource.</summary>
    [AvaloniaFact]
    public void OnlyOptingInChangesDarkAndNothingElse()
    {
        string[] names = [.. typeof(DarkPaletteTests).Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith("Nvt.Core.Avalonia.Tests.Theme.Source.", StringComparison.Ordinal))
            .Select(name => name["Nvt.Core.Avalonia.Tests.Theme.Source.".Length..^4])];
        Assert.Contains(Neutral, names);
        Assert.All(names, name => Assert.DoesNotContain(Neutral, ThemeContractTests.ReadExtracted(name).ToString(), StringComparison.Ordinal));

        var host = new Window();
        try
        {
            // Every Core dictionary of keys that a host can merge, the neutral one aside. ThemeTokens goes last, as it holds the live values.
            string[] dictionaries = [.. names.Where(name => ThemeContractTests.ReadExtracted(name).Root!.Name.LocalName == "ResourceDictionary")];
            foreach (string name in dictionaries.Where(name => name != Neutral &&
                !name.StartsWith("Shape", StringComparison.Ordinal) && !name.StartsWith("RestFill", StringComparison.Ordinal))
                .OrderBy(name => name == "ThemeTokens"))
                host.Resources.MergedDictionaries.Add(Include(name));
            string[] keys = [.. dictionaries.SelectMany(name => ThemeContractTests.ReadExtracted(name).Descendants()
                .Attributes(ThemeContractTests.Xaml + "Key")).Select(attribute => attribute.Value)
                .Where(key => key is not ("Light" or "Dark")).Distinct(StringComparer.Ordinal)];

            Dictionary<string, (object Value, string Shown)> light = Read(host, keys, ThemeVariant.Light);
            Dictionary<string, (object Value, string Shown)> dark = Read(host, keys, ThemeVariant.Dark);
            ThemeDarkPalettes.SetDarkPalette(host.Resources, ThemeDarkPalette.Neutral);
            ThemeDarkPalettes.SetDarkPalette(host.Resources, ThemeDarkPalette.Neutral);
            Assert.Equal(light, Read(host, keys, ThemeVariant.Light));
            Dictionary<string, (object Value, string Shown)> neutral = Read(host, keys, ThemeVariant.Dark);
            Assert.NotEqual(dark["NfcSurfaceBrush"].Shown, neutral["NfcSurfaceBrush"].Shown);

            // Keys that share one brush by default still share one brush, so no alias keeps a navy color.
            // The selected tab fills and label are the exception: the neutral palette separates them from other selections.
            string[] shared = [.. keys.Where(key => !key.StartsWith("Nvt.Tab.Selected", StringComparison.Ordinal))];
            Assert.All(shared, key => Assert.All(shared.Where(other => ReferenceEquals(dark[key].Value, dark[other].Value)),
                other => Assert.True(ReferenceEquals(neutral[key].Value, neutral[other].Value), $"{other} does not follow {key}")));

            ThemeDarkPalettes.SetDarkPalette(host.Resources, ThemeDarkPalette.Navy);
            ThemeDarkPalettes.SetDarkPalette(host.Resources, ThemeDarkPalette.Navy);
            Assert.Equal(light, Read(host, keys, ThemeVariant.Light));
            Assert.Equal(dark, Read(host, keys, ThemeVariant.Dark));
        }
        finally { host.Close(); }
    }

    /// <summary>An open tooltip follows the Dark palette and keeps application overrides merged after ThemeTokens.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpenToolTipFollowsDarkPaletteChanges(bool overrideSurface)
    {
        var target = new Button { Content = "Details" };
        var text = new TextBlock { Text = "Show details" };
        ToolTip.SetTip(target, text);
        var host = ToolTipTestHost.Create(target, dark: true);
        var app = Application.Current!;
        var original = app.Resources;
        try
        {
            var resources = host.Resources;
            if (overrideSurface)
            {
                resources = LoadOverrideSample();
                app.Resources = resources;
            }
            else resources.MergedDictionaries.Add(Include("ThemeTokens"));

            ToolTip tip = ToolTipTestHost.Open(host, target, text);
            foreach (ThemeDarkPalette palette in new[] { ThemeDarkPalette.Navy, ThemeDarkPalette.Neutral, ThemeDarkPalette.Navy })
            {
                ThemeDarkPalettes.SetDarkPalette(resources, palette);
                Flush(host);
                Assert.True(ToolTip.GetIsOpen(target));
                Assert.Equal(overrideSurface ? Colors.Red : ResourceColor(host, "NfcSurfaceBrush"), ColorOf(tip.Background));
                Assert.Equal(ResourceColor(host, "NfcBorderSoftBrush"), ColorOf(tip.BorderBrush));
                Assert.Equal(ResourceColor(host, "NfcTextBrush"), ColorOf(tip.Foreground));
                Assert.Equal(ColorOf(tip.Foreground), ColorOf(text.Foreground));
            }
        }
        finally
        {
            ToolTip.SetIsOpen(target, false);
            host.Close();
            app.Resources = original;
        }
    }

    /// <summary>Navy removes only what Core added here, not a dictionary of the application that holds the neutral palette.</summary>
    [AvaloniaFact]
    public void NavyKeepsAWrapperThatAlreadyHoldsTheNeutralPalette()
    {
        var wrapper = new ResourceDictionary();
        wrapper.MergedDictionaries.Add(Include("ThemeTokens"));
        ThemeDarkPalettes.SetDarkPalette(wrapper, ThemeDarkPalette.Neutral);
        var resources = new ResourceDictionary();
        resources.MergedDictionaries.Add(wrapper);
        ThemeDarkPalettes.SetDarkPalette(resources, ThemeDarkPalette.Navy);
        Assert.Same(wrapper, Assert.Single(resources.MergedDictionaries));
    }

    /// <summary>A dictionary that the application merges after ThemeTokens still wins over the neutral palette.</summary>
    [AvaloniaFact]
    public void ApplicationOverridesStillWin()
    {
        var resources = new ResourceDictionary();
        var own = new ResourceDictionary { ["NfcSurfaceBrush"] = Brushes.Red };
        resources.MergedDictionaries.Add(Include("ThemeTokens"));
        resources.MergedDictionaries.Add(own);
        ThemeDarkPalettes.SetDarkPalette(resources, ThemeDarkPalette.Neutral);
        Assert.Same(own, resources.MergedDictionaries[2]);
        Assert.True(resources.TryGetResource("NfcSurfaceBrush", ThemeVariant.Dark, out object? surface));
        Assert.Same(Brushes.Red, surface);
    }

    /// <summary>Compiled XAML leaves no ResourceInclude, and an override merged after ThemeTokens still wins.</summary>
    [AvaloniaFact]
    public void CompiledXamlOverrideStillWins()
    {
        var resources = LoadOverrideSample();
        Assert.DoesNotContain(resources.MergedDictionaries, dictionary => dictionary is ResourceInclude);
        foreach (ThemeDarkPalette palette in new[] { ThemeDarkPalette.Neutral, ThemeDarkPalette.Navy })
        {
            ThemeDarkPalettes.SetDarkPalette(resources, palette);
            Assert.Equal(palette == ThemeDarkPalette.Neutral ? 3 : 2, resources.MergedDictionaries.Count);
            Assert.True(resources.TryGetResource("NfcSurfaceBrush", ThemeVariant.Dark, out object? surface));
            Assert.Equal(Colors.Red, ((ISolidColorBrush)surface!).Color);
        }
    }

    /// <summary>
    /// A selected ghost toggle is accent coloured by default. Only the neutral Dark palette gives it the fixed greys, with
    /// a border of the same color (a flat one takes the fill only), and no ring when it is not selected.
    /// The application sets its seven accent keys at application level, and the grey fill ignores them.
    /// </summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void OnlyNeutralDarkFillsASelectedGhostToggle(bool dark, bool optIn)
    {
        var ghost = new ToggleButton { Classes = { "actionGhost" }, Content = "Tab", IsChecked = true };
        var flat = new ToggleButton { Classes = { "actionGhost", "flat" }, Content = "Flat", IsChecked = true };
        using var scope = new AccentSelectionScope("NFH", dark);
        IResourceDictionary resources = Application.Current!.Resources;
        if (optIn) ThemeDarkPalettes.SetDarkPalette(resources, ThemeDarkPalette.Neutral);
        Window host = scope.Show(new StackPanel { Children = { ghost, flat } });
        bool filled = dark && optIn;
        foreach ((string state, string fill) in new[] { ("", "#45464A"), (":pointerover", "#505156"), (":pressed", "#5A5B60") })
        {
            foreach (ToggleButton button in new[] { ghost, flat })
            {
                if (state.Length > 0) ((IPseudoClasses)button.Classes).Set(state, true);
                Flush(host);
                Freeze(host);
                Color own = ChoiceTestHost.ColorOf(button.Background);
                if (filled) Assert.Equal(Color.Parse(fill), own);
                else Assert.NotEqual(Color.Parse(fill), own);
                Assert.Equal(own, ChoiceTestHost.ColorOf(RoleBorder(button).Background));
                if (filled && button == ghost) Assert.Equal(own, ChoiceTestHost.ColorOf(RoleBorder(button).BorderBrush));
            }
        }

        ((IPseudoClasses)ghost.Classes).Set(":pressed", false);
        ((IPseudoClasses)ghost.Classes).Set(":pointerover", false);
        Flush(host);
        Freeze(host);
        Color before = ChoiceTestHost.ColorOf(RoleBorder(ghost).Background);
        resources["NfcAccentBrush"] = new SolidColorBrush(Color.Parse("#F2EFE6"));
        Flush(host);
        Freeze(host);
        Assert.Equal(before, ChoiceTestHost.ColorOf(RoleBorder(ghost).Background));

        ghost.IsChecked = false;
        Flush(host);
        Freeze(host);
        if (filled) Assert.Equal(Colors.Transparent, ChoiceTestHost.ColorOf(ghost.BorderBrush));
    }

    /// <summary>
    /// A resting borderless icon button draws the accent, and a pressed filled primary button draws the control brush.
    /// Only the neutral Dark palette turns the icon grey and darkens the pressed fill.
    /// </summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void OnlyNeutralDarkGreysAGhostIconAndDarkensAPressedPrimary(bool dark, bool optIn)
    {
        var icon = new Button { Classes = { "actionIconButton", "actionGhost" }, Content = "<" };
        var primary = new Button { Classes = { "actionPrimary", "floating" }, Content = "Run" };
        using var scope = new AccentSelectionScope("NFH", dark);
        if (optIn) ThemeDarkPalettes.SetDarkPalette(Application.Current!.Resources, ThemeDarkPalette.Neutral);
        Window host = scope.Show(new StackPanel { Children = { icon, primary } });
        ((IPseudoClasses)primary.Classes).Set(":pressed", true);
        Flush(host);
        Freeze(host);
        bool neutral = dark && optIn;
        Assert.Equal(ChoiceTestHost.ResourceColor(icon, neutral ? "NfcTextSecondaryBrush" : "NfcAccentBrush"),
            ChoiceTestHost.ColorOf(icon.Foreground));
        Border body = Assert.Single(primary.GetVisualDescendants().OfType<Border>(), part => part.Name == "RoleBorder");
        Assert.Equal(ChoiceTestHost.ResourceColor(primary, neutral ? "Nvt.Button.PrimaryPressedFillBrush" : "NfcAccentStrongBrush"),
            ChoiceTestHost.ColorOf(primary.Background));
        Assert.Equal(ChoiceTestHost.ColorOf(primary.Background), ChoiceTestHost.ColorOf(body.Background));

        // Hover keeps its own color.
        ((IPseudoClasses)icon.Classes).Set(":pointerover", true);
        Flush(host);
        Freeze(host);
        Assert.Equal(ChoiceTestHost.ResourceColor(icon, "NfcAccentStrongBrush"), ChoiceTestHost.ColorOf(icon.Foreground));
    }

    private static Border RoleBorder(ToggleButton button) =>
        Assert.Single(button.GetVisualDescendants().OfType<Border>(), part => part.Name == "RoleBorder");

    private static ResourceDictionary LoadOverrideSample() =>
        (ResourceDictionary)AvaloniaXamlLoader.Load(new Uri("avares://Nvt.Core.Avalonia.Tests/Theme/DarkPaletteOverrideSample.axaml"));

    private static ResourceInclude Include(string name)
    {
        var uri = new Uri($"avares://Nvt.Core.Avalonia/Theme/{name}.axaml");
        return new ResourceInclude(uri) { Source = uri };
    }

    // The instance shows sharing; the text shows the value, because derived brushes change in place.
    private static Dictionary<string, (object Value, string Shown)> Read(Window host, string[] keys, ThemeVariant variant)
    {
        host.RequestedThemeVariant = variant;
        return keys.ToDictionary(key => key, key =>
        {
            Assert.True(host.TryFindResource(key, variant, out object? value), key);
            return (value!, value is ISolidColorBrush brush ? $"{brush.Color} {brush.Opacity}" : value!.ToString()!);
        }, StringComparer.Ordinal);
    }
}
