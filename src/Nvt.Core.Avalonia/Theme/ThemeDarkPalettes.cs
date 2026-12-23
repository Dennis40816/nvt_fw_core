// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using Avalonia;
using Avalonia.Controls;
using Avalonia.Markup.Xaml.Styling;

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
    /// <summary>Adds or removes the neutral dictionary and updates attached controls through dynamic resources.</summary>
    /// <remarks>The neutral dictionary goes directly after the <c>ThemeTokens.axaml</c> include, so application dictionaries merged later still win.
    /// Without that include among the merged dictionaries, it goes last.</remarks>
    /// <param name="resources">The resources that merge <c>ThemeTokens.axaml</c> with a <c>ResourceInclude</c>. Update them on the UI thread.</param>
    /// <param name="palette">The Dark palette to apply.</param>
    /// <exception cref="ArgumentNullException"><paramref name="resources"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="palette"/> is undefined.</exception>
    /// <exception cref="InvalidOperationException">The caller is outside the UI thread.</exception>
    public static void SetDarkPalette(IResourceDictionary resources, ThemeDarkPalette palette)
    {
        ArgumentNullException.ThrowIfNull(resources);
        if (!Enum.IsDefined(palette)) throw new ArgumentOutOfRangeException(nameof(palette));
        (resources as AvaloniaObject ?? Application.Current)?.VerifyAccess();

        var uri = new Uri("avares://Nvt.Core.Avalonia/Theme/DarkPaletteNeutral.axaml");
        var tokens = new Uri("avares://Nvt.Core.Avalonia/Theme/ThemeTokens.axaml");
        var dictionaries = resources.MergedDictionaries;
        var previous = dictionaries.OfType<ResourceInclude>().FirstOrDefault(include => include.Source == uri);
        if (palette == ThemeDarkPalette.Navy)
        {
            if (previous is not null) dictionaries.Remove(previous);
        }
        else if (previous is null)
        {
            var merged = dictionaries.OfType<ResourceInclude>().FirstOrDefault(include => include.Source == tokens);
            dictionaries.Insert(merged is null ? dictionaries.Count : dictionaries.IndexOf(merged) + 1,
                new ResourceInclude(uri) { Source = uri });
        }
    }
}
