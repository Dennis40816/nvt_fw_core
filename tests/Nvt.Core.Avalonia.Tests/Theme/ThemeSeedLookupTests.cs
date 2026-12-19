// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Nvt.Core.Avalonia.Theme;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Checks the public seed provider's empty state and first-lookup snapshot.</summary>
public sealed class ThemeSeedLookupTests
{
    /// <summary>A missing variant selects the explicitly supplied Light seed.</summary>
    [AvaloniaFact]
    public void NullVariantUsesLightSeed()
    {
        var seeds = new ThemeSeeds { LightAccent = Color.Parse("#1557E9"), DarkAccent = Colors.Orange };

        bool found = seeds.TryGetResource("NfcAccentBrush", null, out var actual);

        Assert.True(found);
        Assert.Equal(Color.Parse("#1557E9"), Assert.IsType<SolidColorBrush>(actual).Color);
    }

    /// <summary>Seed edits after the first lookup do not alter the captured palette.</summary>
    [AvaloniaFact]
    public void FirstLookupCapturesSeedValues()
    {
        var seeds = new ThemeSeeds { LightAccent = Color.Parse("#1557E9") };
        Assert.True(seeds.TryGetResource("NfcAccentBrush", ThemeVariant.Light, out _));

        seeds.LightAccent = Colors.Orange;

        Assert.True(seeds.TryGetResource("NfcAccentBrush", ThemeVariant.Light, out var actual));
        Assert.Equal(Color.Parse("#1557E9"), Assert.IsType<SolidColorBrush>(actual).Color);
    }

    /// <summary>An unsuccessful lookup while empty does not freeze later seed initialization.</summary>
    [AvaloniaFact]
    public void EmptyLookupAllowsLaterSeedInitialization()
    {
        var seeds = new ThemeSeeds();
        Assert.False(seeds.TryGetResource("NfcAccentBrush", ThemeVariant.Light, out var missing));
        Assert.Null(missing);

        seeds.LightAccent = Color.Parse("#1557E9");

        Assert.True(seeds.HasResources);
        Assert.True(seeds.TryGetResource("NfcAccentBrush", ThemeVariant.Light, out var actual));
        Assert.Equal(Color.Parse("#1557E9"), Assert.IsType<SolidColorBrush>(actual).Color);
    }

    /// <summary>A populated provider still reports an unknown key as missing.</summary>
    [AvaloniaFact]
    public void UnknownResourceReturnsFalseAndNull()
    {
        var seeds = new ThemeSeeds { LightAccent = Color.Parse("#1557E9") };

        bool found = seeds.TryGetResource("Test.MissingSeedResource", ThemeVariant.Light, out var actual);

        Assert.False(found);
        Assert.Null(actual);
    }
}
