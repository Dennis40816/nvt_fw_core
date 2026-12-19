// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Xml.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.Styling;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Pins NFC's eight frozen font values and their compatibility consumers.</summary>
public sealed class NfcLegacyFontTests
{
    /// <summary>Ports NFC's exact family and size assertions to the Core resource names.</summary>
    [AvaloniaTheory]
    [InlineData(false, "NfcFontSize10", "Nvt.Font.NfcLegacy.Size10", 10d)]
    [InlineData(true, "NfcFontSize10", "Nvt.Font.NfcLegacy.Size10", 10d)]
    [InlineData(false, "NfcFontSize11", "Nvt.Font.NfcLegacy.Size11", 11d)]
    [InlineData(true, "NfcFontSize11", "Nvt.Font.NfcLegacy.Size11", 11d)]
    [InlineData(false, "NfcFontSize12", "Nvt.Font.NfcLegacy.Size12", 12d)]
    [InlineData(true, "NfcFontSize12", "Nvt.Font.NfcLegacy.Size12", 12d)]
    [InlineData(false, "NfcFontSize13", "Nvt.Font.NfcLegacy.Size13", 13d)]
    [InlineData(true, "NfcFontSize13", "Nvt.Font.NfcLegacy.Size13", 13d)]
    [InlineData(false, "NfcFontSize14", "Nvt.Font.NfcLegacy.Size14", 14d)]
    [InlineData(true, "NfcFontSize14", "Nvt.Font.NfcLegacy.Size14", 14d)]
    [InlineData(false, "NfcFontSize16", "Nvt.Font.NfcLegacy.Size16", 16d)]
    [InlineData(true, "NfcFontSize16", "Nvt.Font.NfcLegacy.Size16", 16d)]
    public void CoreAndCompatibilitySizesMatchFrozenNfcValues(bool dark, string legacyKey, string coreKey, double expected)
    {
        var uri = new Uri("avares://Nvt.Core.Avalonia/Theme/NfcLegacyFontTokens.axaml");
        var include = new ResourceInclude(uri) { Source = uri };
        var variant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var coreConsumer = new TextBlock();
        var legacyConsumer = new TextBlock();
        coreConsumer.Bind(TextBlock.FontSizeProperty, new DynamicResourceExtension(coreKey));
        legacyConsumer.Bind(TextBlock.FontSizeProperty, new DynamicResourceExtension(legacyKey));
        var host = new Window
        {
            RequestedThemeVariant = variant,
            Content = new StackPanel { Children = { coreConsumer, legacyConsumer } },
        };
        try
        {
            host.Show();

            Assert.Equal(8, Assert.IsType<ResourceDictionary>(include.Loaded).Count);
            Assert.Contains(coreKey, include.Loaded.Keys);
            Assert.True(include.TryGetResource(coreKey, variant, out object? standalone), coreKey);
            Assert.True(host.TryFindResource(coreKey, variant, out object? core), coreKey);
            Assert.True(host.TryFindResource(legacyKey, variant, out object? legacy), legacyKey);
            Assert.Equal(expected, Assert.IsType<double>(standalone));
            Assert.Equal(expected, Assert.IsType<double>(core));
            Assert.Equal(expected, Assert.IsType<double>(legacy));
            Assert.Equal(expected, coreConsumer.FontSize);
            Assert.Equal(expected, legacyConsumer.FontSize);
            host.Resources[coreKey] = 37d;
            host.Resources[legacyKey] = 39d;
            Assert.Equal(37d, coreConsumer.FontSize);
            Assert.Equal(39d, legacyConsumer.FontSize);
        }
        finally { host.Close(); }
    }

    /// <summary>Both public font-family names resolve and apply to live text consumers in either theme.</summary>
    [AvaloniaTheory]
    [InlineData(false, "NfcUiFontFamily", "Nvt.Font.NfcLegacy.Ui.Family",
        "fonts:Inter#Inter, Microsoft JhengHei UI, Noto Sans CJK TC, Noto Sans TC, Segoe UI")]
    [InlineData(true, "NfcUiFontFamily", "Nvt.Font.NfcLegacy.Ui.Family",
        "fonts:Inter#Inter, Microsoft JhengHei UI, Noto Sans CJK TC, Noto Sans TC, Segoe UI")]
    [InlineData(false, "NfcTechnicalFontFamily", "Nvt.Font.NfcLegacy.Technical.Family", "Cascadia Mono, Consolas")]
    [InlineData(true, "NfcTechnicalFontFamily", "Nvt.Font.NfcLegacy.Technical.Family", "Cascadia Mono, Consolas")]
    public void CoreAndCompatibilityFamiliesMatchFrozenNfcValues(bool dark, string legacyKey, string coreKey, string expected)
    {
        var uri = new Uri("avares://Nvt.Core.Avalonia/Theme/NfcLegacyFontTokens.axaml");
        var include = new ResourceInclude(uri) { Source = uri };
        var variant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var family = new FontFamily(expected);
        var coreConsumer = new TextBlock();
        var legacyConsumer = new TextBlock();
        coreConsumer.Bind(TextBlock.FontFamilyProperty, new DynamicResourceExtension(coreKey));
        legacyConsumer.Bind(TextBlock.FontFamilyProperty, new DynamicResourceExtension(legacyKey));
        var host = new Window
        {
            RequestedThemeVariant = variant,
            Content = new StackPanel { Children = { coreConsumer, legacyConsumer } },
        };
        try
        {
            host.Show();

            Assert.Equal(8, Assert.IsType<ResourceDictionary>(include.Loaded).Count);
            Assert.Contains(coreKey, include.Loaded.Keys);
            Assert.True(include.TryGetResource(coreKey, variant, out object? standalone), coreKey);
            Assert.True(host.TryFindResource(coreKey, variant, out object? core), coreKey);
            Assert.True(host.TryFindResource(legacyKey, variant, out object? legacy), legacyKey);
            Assert.Equal(family, Assert.IsType<FontFamily>(standalone));
            Assert.Equal(family, Assert.IsType<FontFamily>(core));
            Assert.Same(core, Assert.IsType<FontFamily>(legacy));
            Assert.Equal(family, coreConsumer.FontFamily);
            Assert.Equal(family, legacyConsumer.FontFamily);
            host.Resources[coreKey] = FontFamily.Default;
            host.Resources[legacyKey] = FontFamily.Default;
            Assert.Equal(FontFamily.Default, coreConsumer.FontFamily);
            Assert.Equal(FontFamily.Default, legacyConsumer.FontFamily);
        }
        finally { host.Close(); }
    }

    /// <summary>Checks compiled StaticResource and DynamicResource consumers against frozen text layout.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompatibilityConsumersKeepFontsSizesAndWrapping(bool dark)
    {
        var uri = new Uri("avares://Nvt.Core.Avalonia.Tests/Theme/LegacyFontConsumers.axaml");
        var include = new ResourceInclude(uri) { Source = uri };
        var host = new Window { RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light };
        host.Resources.MergedDictionaries.Add(include);
        XElement baseline = ThemeContractTests.ReadBaseline("ThemeTokens").Root!;
        foreach ((string role, string text) in new[]
        {
            ("Ui", "Memory processing details"),
            ("Ui", "記憶體處理詳細資料"),
            ("Technical", "0x12AB 1.2.3"),
        })
        {
            string family = Assert.Single(baseline.Elements(), element =>
                element.Attribute(ThemeContractTests.Xaml + "Key")?.Value == $"Nfc{role}FontFamily").Value;
            double size = role == "Ui" ? 14 : 13;
            FontWeight weight = role == "Ui" ? FontWeight.SemiBold : FontWeight.Normal;
            var original = new TextBlock
            {
                Text = text,
                FontFamily = new FontFamily(family),
                FontSize = size,
                FontWeight = weight,
                TextWrapping = TextWrapping.Wrap,
            };
            original.Measure(new Size(96, double.PositiveInfinity));
            original.Arrange(new Rect(original.DesiredSize));
            foreach (string mode in new[] { "Static", "Dynamic" })
            {
                Assert.True(include.TryGetResource(mode + role, host.ActualThemeVariant, out object? resource));
                TextBlock consumer = Assert.IsType<TextBlock>(resource);
                host.Content = consumer;
                consumer.Text = text;
                consumer.Measure(new Size(96, double.PositiveInfinity));
                consumer.Arrange(new Rect(consumer.DesiredSize));
                Assert.Equal(original.FontFamily, consumer.FontFamily);
                Assert.Equal(size, consumer.FontSize);
                Assert.Equal(weight, consumer.FontWeight);
                Assert.Equal(original.TextWrapping, consumer.TextWrapping);
                Assert.Equal(original.DesiredSize, consumer.DesiredSize);
                Assert.Equal(original.Bounds, consumer.Bounds);
            }
        }

        host.Close();
    }
}
