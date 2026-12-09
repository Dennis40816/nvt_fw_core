// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Nvt.Core.Theming;

namespace Nvt.Core.Avalonia.Theme;

/// <summary>Provides optional Light and Dark seed colors through merged resources. Values are captured on first lookup.</summary>
public sealed class ThemeSeeds : ResourceProvider
{
    /// <summary>Gets or sets the optional accent seed for Light.</summary>
    public Color? LightAccent { get; set; }

    /// <summary>Gets or sets the optional neutral seed for Light.</summary>
    public Color? LightNeutral { get; set; }

    /// <summary>Gets or sets the optional danger seed for Light.</summary>
    public Color? LightDanger { get; set; }

    /// <summary>Gets or sets the optional success seed for Light.</summary>
    public Color? LightSuccess { get; set; }

    /// <summary>Gets or sets the optional warning seed for Light.</summary>
    public Color? LightWarning { get; set; }

    /// <summary>Gets or sets the optional accent seed for Dark.</summary>
    public Color? DarkAccent { get; set; }

    /// <summary>Gets or sets the optional neutral seed for Dark.</summary>
    public Color? DarkNeutral { get; set; }

    /// <summary>Gets or sets the optional danger seed for Dark.</summary>
    public Color? DarkDanger { get; set; }

    /// <summary>Gets or sets the optional success seed for Dark.</summary>
    public Color? DarkSuccess { get; set; }

    /// <summary>Gets or sets the optional warning seed for Dark.</summary>
    public Color? DarkWarning { get; set; }

    private static readonly (string Text, string[] Layers, double MinimumRatio)[] _contrastFloors =
    [
        ("NfcTextSecondaryBrush", ["NfcSurfaceSubtleBrush", "Nvt.Interaction.PressedBrush"], 4.5),
        ("NfcAccentBrush", ["NfcSelectionSurfaceBrush"], 4.5),
        ("NfcTextMutedBrush", ["Nvt.Controls.SelectedBrush"], 4.5),
        // Contrast is symmetric: adjust the seeded fill while its white label/knob stays fixed.
        ("Nvt.Toggle.DangerFillBrush", ["Nvt.Toggle.KnobBrush"], 4.5),
        ("Nvt.Toggle.DangerFillPointerOverBrush", ["Nvt.Toggle.KnobBrush"], 4.5),
        ("Nvt.Toggle.DangerFillPressedBrush", ["Nvt.Toggle.KnobBrush"], 4.5),
    ];

    private ResourceDictionary? _resources;

    /// <inheritdoc />
    public override bool HasResources => LightAccent.HasValue || DarkAccent.HasValue || LightNeutral.HasValue || DarkNeutral.HasValue ||
        LightDanger.HasValue || DarkDanger.HasValue || LightSuccess.HasValue || DarkSuccess.HasValue || LightWarning.HasValue || DarkWarning.HasValue;

    /// <inheritdoc />
    public override bool TryGetResource(object key, ThemeVariant? theme, out object? value)
    {
        value = null;
        return HasResources && (_resources ??= Build()).TryGetResource(key, theme ?? ThemeVariant.Light, out value);
    }

    private ResourceDictionary Build()
    {
        var defaults = (ResourceDictionary)AvaloniaXamlLoader.Load(new Uri("avares://Nvt.Core.Avalonia/Theme/ThemeTokens.axaml"));
        var result = new ResourceDictionary();
        foreach (ThemeVariant variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            bool dark = variant == ThemeVariant.Dark;
            var seeds = new Dictionary<string, (Color? Color, string Default)>(StringComparer.Ordinal)
            {
                ["Accent"] = (dark ? DarkAccent : LightAccent, "NfcAccentBrush"),
                ["Neutral"] = (dark ? DarkNeutral : LightNeutral, "NfcBorderSoftBrush"),
                ["Danger"] = (dark ? DarkDanger : LightDanger, "NfcDangerTextBrush"),
                ["Success"] = (dark ? DarkSuccess : LightSuccess, "NfcSuccessTextBrush"),
                ["Warning"] = (dark ? DarkWarning : LightWarning, "NfcWarningTextBrush"),
            };
            var colors = Colors(defaults, variant).ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);
            var families = new Dictionary<SolidColorBrush, string>(ReferenceEqualityComparer.Instance);
            foreach ((string key, SolidColorBrush brush) in colors)
                if (Family(key) is { } family && BindingOperations.GetBindingExpressionBase(brush, AccentBrush.FromProperty) == null) families[brush] = family;
            var overrides = new ResourceDictionary();
            var replacements = new Dictionary<SolidColorBrush, SolidColorBrush>(ReferenceEqualityComparer.Instance);
            foreach ((string key, SolidColorBrush brush) in colors)
            {
                if (!families.TryGetValue(brush, out string? family) || seeds[family].Color is not { } seed) continue;
                // The accent is used opaque: the contrast floors cannot hold for a translucent one.
                Color color = family == "Accent" ? Color.FromRgb(seed.R, seed.G, seed.B) : Color.FromUInt32(ColorSeed.Derive(brush.Color.ToUInt32(),
                    colors[seeds[family].Default].Color.ToUInt32(), seed.ToUInt32()));
                if (!replacements.TryGetValue(brush, out SolidColorBrush? replacement))
                    replacements[brush] = replacement = new SolidColorBrush(color, brush.Opacity);
                overrides[key] = replacement;
            }
            SolidColorBrush Brush(string key)
            {
                if (key == "Nvt.Controls.SelectedBrush")
                    return new SolidColorBrush(Color.FromUInt32(ColorMix.Blend(Brush("NfcSurfaceBrush").Color.ToUInt32(),
                        Brush("NfcAccentBrush").Color.ToUInt32(), AccentBrush.GetAmount(colors[key]))));
                return overrides.TryGetValue(key, out object? value) ? (SolidColorBrush)value! : colors[key];
            }
            foreach ((string token, string[] layers, double minimum) in _contrastFloors)
            {
                if (!overrides.TryGetValue(token, out object? value))
                {
                    // A seeded accent can darken the selected fill under otherwise unchanged muted text.
                    if (token != "NfcTextMutedBrush" || seeds["Accent"].Color is null) continue;
                    var replacement = new SolidColorBrush(colors[token].Color, colors[token].Opacity);
                    foreach ((string key, SolidColorBrush brush) in colors)
                        if (ReferenceEquals(brush, colors[token])) overrides[key] = replacement;
                    value = replacement;
                }
                var text = (SolidColorBrush)value!;
                Color background = Brush(layers[0]).Color;
                foreach (string layer in layers.Skip(1))
                {
                    Color color = Brush(layer).Color;
                    background = Color.FromUInt32(ColorMix.Blend(background.ToUInt32(),
                        Color.FromRgb(color.R, color.G, color.B).ToUInt32(), color.A / 255.0));
                }
                text.Color = Color.FromUInt32(ColorContrast.EnsureRatio(text.Color.ToUInt32(), background.ToUInt32(), minimum));
            }
            result.ThemeDictionaries[variant] = overrides;
        }
        return result;
    }

    // Inspect compiled resources, including aliases, without duplicating AXAML values or deriving accent roles again.
    internal static IEnumerable<KeyValuePair<string, SolidColorBrush>> Colors(IResourceProvider provider, ThemeVariant variant)
    {
        if (provider is ResourceInclude include) provider = include.Loaded;
        if (provider is not IResourceDictionary dictionary) yield break;
        foreach (object key in dictionary.Keys)
            if (key is string name && dictionary.TryGetResource(key, variant, out object? value) && value is SolidColorBrush brush)
                yield return new(name, brush);
        if (dictionary.ThemeDictionaries.TryGetValue(variant, out IThemeVariantProvider? themed))
            foreach (var entry in Colors((IResourceProvider)themed, variant)) yield return entry;
        foreach (IResourceProvider merged in dictionary.MergedDictionaries)
            foreach (var entry in Colors(merged, variant)) yield return entry;
    }

    internal static string? Family(string key)
    {
        if (key.StartsWith("NfcAccent", StringComparison.Ordinal)) return "Accent";
        if (key.StartsWith("NfcDanger", StringComparison.Ordinal) || key.StartsWith("NfcCritical", StringComparison.Ordinal) ||
            key.StartsWith("Nvt.Toggle.DangerFill", StringComparison.Ordinal)) return "Danger";
        if (key.StartsWith("NfcSuccess", StringComparison.Ordinal)) return "Success";
        if (key.StartsWith("NfcWarning", StringComparison.Ordinal) || key.StartsWith("NfcCaution", StringComparison.Ordinal)) return "Warning";
        if (key.StartsWith("NfcText", StringComparison.Ordinal) || key.StartsWith("NfcBorder", StringComparison.Ordinal) ||
            key.StartsWith("Nvt.Interaction.", StringComparison.Ordinal) ||
            // Classify inline-owned brushes only. Aliases inherit the target object's family, including fixed focus.
            key is "Nvt.Input.Inline.FillBrush" or "Nvt.Input.Inline.HoverFillBrush" or "Nvt.Input.Inline.DisabledFillBrush" or
                "Nvt.Input.Inline.EditingFillBrush" or "Nvt.Input.Inline.ReadOnlyFillBrush" or
                "Nvt.Input.Inline.BorderBrush" or "Nvt.Input.Inline.HoverBorderBrush" ||
            key is "NfcAppBackgroundBrush" or "NfcSurfaceBrush" or "NfcSurfaceSubtleBrush" or "NfcSelectionSurfaceBrush" or
                "NfcSecondaryActionPressedBrush" or "NfcDividerBrush" or "NfcModalScrimBrush" or "Nvt.Form.PressedFillBrush" or
                "Nvt.Toggle.SegmentRestBrush" or "Nvt.Controls.ChoiceForegroundBrush" or
                "Nvt.Controls.ExpanderPressedForegroundBrush" or "Nvt.Controls.ExpanderDisabledForegroundBrush") return "Neutral";
        return null;
    }
}
