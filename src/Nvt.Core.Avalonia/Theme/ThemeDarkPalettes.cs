// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;

namespace Nvt.Core.Avalonia.Theme;

/// <summary>Chooses the colors of the Dark theme. Light is the same with every value.</summary>
public enum ThemeDarkPalette
{
    /// <summary>Uses the navy slate surfaces. This is the default.</summary>
    Navy,

    /// <summary>Uses neutral black surfaces and warm white text. Accents stay the application's own.</summary>
    Neutral,
}

/// <summary>Changes the Dark palette at the resource root that merges <c>ThemeTokens.axaml</c>.</summary>
public static class ThemeDarkPalettes
{
    private static readonly Uri NeutralUri = new("avares://Nvt.Core.Avalonia/Theme/DarkPaletteNeutral.axaml");

    /// <summary>Adds or removes the neutral dictionary and updates attached controls through dynamic resources.</summary>
    /// <remarks>The neutral dictionary goes directly after the merged <c>ThemeTokens.axaml</c> dictionary, so application dictionaries merged later still win.
    /// Core finds that dictionary by <c>Nvt.Controls.PaletteMode</c>. Without it among the merged dictionaries, the neutral one goes last.</remarks>
    /// <param name="resources">The resources that merge <c>ThemeTokens.axaml</c> directly, in XAML or in code. Update them on the UI thread.</param>
    /// <param name="palette">The Dark palette to apply.</param>
    /// <exception cref="ArgumentNullException"><paramref name="resources"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="palette"/> is undefined.</exception>
    /// <exception cref="InvalidOperationException">The caller is outside the UI thread.</exception>
    public static void SetDarkPalette(IResourceDictionary resources, ThemeDarkPalette palette)
    {
        ArgumentNullException.ThrowIfNull(resources);
        if (!Enum.IsDefined(palette)) throw new ArgumentOutOfRangeException(nameof(palette));
        (resources as AvaloniaObject ?? Application.Current)?.VerifyAccess();

        var dictionaries = resources.MergedDictionaries;
        // Only the include that Core adds. A wrapper of the application that also holds the neutral palette stays.
        var previous = dictionaries.OfType<ResourceInclude>().FirstOrDefault(include => include.Source == NeutralUri);
        if (palette == ThemeDarkPalette.Navy)
        {
            if (previous is not null) dictionaries.Remove(previous);
        }
        else if (previous is null)
        {
            var tokens = dictionaries.LastOrDefault(dictionary => DarkMode(dictionary) == "Default");
            dictionaries.Insert(tokens is null ? dictionaries.Count : dictionaries.IndexOf(tokens) + 1,
                new ResourceInclude(NeutralUri) { Source = NeutralUri });
        }
    }

    // Only Core defines this key. Compiled XAML turns a ResourceInclude into a plain dictionary without its source uri.
    private static string? DarkMode(IResourceProvider dictionary) =>
        dictionary.TryGetResource("Nvt.Controls.PaletteMode", ThemeVariant.Dark, out object? mode) ? mode as string : null;
}
