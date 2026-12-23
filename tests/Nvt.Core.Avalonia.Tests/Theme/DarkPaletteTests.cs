// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Nvt.Core.Avalonia.Tests.Choice;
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
            // The selected tab fills are the exception: the neutral palette gives them a stronger fill than other selections.
            string[] shared = [.. keys.Where(key => !key.StartsWith("Nvt.Tab.Selected", StringComparison.Ordinal) ||
                !key.EndsWith("FillBrush", StringComparison.Ordinal))];
            Assert.All(shared, key => Assert.All(shared.Where(other => ReferenceEquals(dark[key].Value, dark[other].Value)),
                other => Assert.True(ReferenceEquals(neutral[key].Value, neutral[other].Value), $"{other} does not follow {key}")));

            ThemeDarkPalettes.SetDarkPalette(host.Resources, ThemeDarkPalette.Navy);
            ThemeDarkPalettes.SetDarkPalette(host.Resources, ThemeDarkPalette.Navy);
            Assert.Equal(light, Read(host, keys, ThemeVariant.Light));
            Assert.Equal(dark, Read(host, keys, ThemeVariant.Dark));
        }
        finally { host.Close(); }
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

    /// <summary>
    /// Without the palette, and in Light with it, the button template shows the brushes of the control, so no pixel changes.
    /// With it, a selected Dark ghost toggle takes the selected tab fill and its border has the same color. A flat one takes the fill only.
    /// The application sets its seven accent keys at application level, and the fill follows the accent brush.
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
        foreach ((string state, string fill) in new[]
        {
            ("", "Nvt.Tab.SelectedFillBrush"), (":pointerover", "Nvt.Tab.SelectedHoverFillBrush"), (":pressed", "Nvt.Tab.SelectedPressedFillBrush"),
        })
        {
            foreach (ToggleButton button in new[] { ghost, flat })
            {
                if (state.Length > 0) ((IPseudoClasses)button.Classes).Set(state, true);
                Flush(host);
                Freeze(host);
                Border body = RoleBorder(button);
                Color own = ChoiceTestHost.ColorOf(button.Background);
                Color expected = filled ? ChoiceTestHost.ResourceColor(button, fill) : own;
                Assert.Equal(expected, ChoiceTestHost.ColorOf(body.Background));
                Assert.Equal(filled && button == ghost ? expected : ChoiceTestHost.ColorOf(button.BorderBrush),
                    ChoiceTestHost.ColorOf(body.BorderBrush));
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
        Assert.Equal(filled, before != ChoiceTestHost.ColorOf(RoleBorder(ghost).Background));
        Assert.Equal(Color.Parse("#F2EFE6"), ChoiceTestHost.ResourceColor(ghost, "Nvt.Toggle.SelectedBrush"));

        ghost.IsChecked = false;
        Flush(host);
        Assert.Equal(ChoiceTestHost.ColorOf(ghost.Background), ChoiceTestHost.ColorOf(RoleBorder(ghost).Background));
        Assert.Equal(filled ? Colors.Transparent : ChoiceTestHost.ColorOf(ghost.BorderBrush), ChoiceTestHost.ColorOf(RoleBorder(ghost).BorderBrush));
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
        Assert.Equal(neutral ? ChoiceTestHost.ResourceColor(primary, "Nvt.Button.PrimaryPressedFillBrush") : ChoiceTestHost.ColorOf(primary.Background),
            ChoiceTestHost.ColorOf(body.Background));
        Assert.Equal(ChoiceTestHost.ResourceColor(primary, "NfcAccentStrongBrush"), ChoiceTestHost.ColorOf(primary.Background));

        // Hover keeps its own color.
        ((IPseudoClasses)icon.Classes).Set(":pointerover", true);
        Flush(host);
        Freeze(host);
        Assert.Equal(ChoiceTestHost.ResourceColor(icon, "NfcAccentStrongBrush"), ChoiceTestHost.ColorOf(icon.Foreground));
    }

    private static Border RoleBorder(ToggleButton button) =>
        Assert.Single(button.GetVisualDescendants().OfType<Border>(), part => part.Name == "RoleBorder");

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
