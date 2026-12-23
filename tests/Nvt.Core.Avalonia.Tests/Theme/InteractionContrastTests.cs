// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Nvt.Core.Avalonia.Tests.Choice;
using Nvt.Core.Avalonia.Tests.Forms;
using Nvt.Core.Avalonia.Theme;
using Xunit;
using static Nvt.Core.Avalonia.Tests.ListMenu.ListMenuTestHost;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Pins the hover, pressed and checked fills, the link underline and the zero-alpha rest fill.</summary>
public sealed class InteractionContrastTests(ITestOutputHelper output)
{
    private const double TextFloor = 4.5;
    private const double GraphicFloor = 3;
    // A fill that shows a state needs this much separation from the surface it sits on. The light toolbar
    // surface is limited to 1.2: a darker hover fill drops the accent link text on it below 4.5:1.
    private const double DarkFillFloor = 1.25;
    private const double LightFillFloor = 1.2;
    private const double TabLiftFloor = 1.25;

    private static readonly string[] _parents = ["NfcSurfaceBrush", "NfcSurfaceSubtleBrush"];
    // The popup presenters resolve to theme surfaces only when the host loads the opt-in PopupSurfaceTokens dictionary.
    private static readonly string[] _popupParents = [.. _parents, "ComboBoxDropDownBackground", "MenuFlyoutPresenterBackground", "FlyoutPresenterBackground"];
    // Translucent state layers: they are composited over the surface before any ratio is taken.
    private static readonly string[] _layers = ["Nvt.Interaction.HoverBrush", "Nvt.Interaction.PressedBrush"];
    // Opaque composites of the layers for roles whose rest background is an opaque surface.
    private static readonly string[] _roleFills = ["Nvt.Interaction.HoverFillBrush", "Nvt.Interaction.PressedFillBrush"];
    private static readonly string[] _fills = ["NfcSelectionSurfaceBrush", "Nvt.Controls.SelectedBrush"];
    // Text that stays on a state fill. Muted text and the accent link swap to the main text colour on hover.
    private static readonly string[] _textOnLayers = ["NfcTextBrush", "NfcTextSecondaryBrush"];
    private static readonly string[] _textOnFills = ["NfcTextBrush", "NfcTextSecondaryBrush", "NfcTextMutedBrush", "NfcAccentStrongBrush"];
    // Rows that the popup contrast host also checks, over every popup parent.
    private static readonly (string Fill, string[] Texts)[] _fluentRowLayers =
    [
        ("ComboBoxItemBackgroundPointerOver", ["ComboBoxItemForegroundPointerOver"]),
        ("MenuFlyoutItemBackgroundPointerOver", ["MenuFlyoutItemForegroundPointerOver"]),
    ];
    private static readonly (string Fill, string Label)[] _popupSelectedLabels =
    [
        ("Nvt.List.SelectedBrush", "Nvt.List.SelectedLabelBrush"),
        ("Nvt.List.SelectedPointerOverBrush", "Nvt.List.SelectedLabelBrush"),
        ("Nvt.List.SelectedPressedBrush", "Nvt.List.SelectedLabelBrush"),
        ("ComboBoxItemBackgroundSelected", "ComboBoxItemForegroundSelected"),
    ];

    private static Window Palette(Window host, bool neutral)
    {
        if (neutral) ThemeDarkPalettes.SetDarkPalette(host.Resources, ThemeDarkPalette.Neutral);
        return host;
    }

    private static IBrush ResourceBrush(Control owner, string key)
    {
        Assert.True(owner.TryFindResource(key, owner.ActualThemeVariant, out object? value), key);
        return Assert.IsAssignableFrom<IBrush>(value);
    }

    // The colour a resource shows when it is painted over an opaque colour that is already on screen.
    private static Color Over(Control owner, string key, Color backdrop) => ShownColor.Over(ResourceBrush(owner, key), backdrop);

    private static Color ParentSurface(Control owner, string key)
    {
        // The app background is the canvas under every parent surface, so it must be opaque itself.
        var canvas = Assert.IsAssignableFrom<ISolidColorBrush>(ResourceBrush(owner, "NfcAppBackgroundBrush"));
        Assert.True(canvas.Color.A == byte.MaxValue && canvas.Opacity >= 1, "NfcAppBackgroundBrush is not opaque.");
        return key == "NfcAppBackgroundBrush" ? canvas.Color : Over(owner, key, canvas.Color);
    }

    private static Color Resolved(Window host, string fill, string parent) => Over(host, fill, ParentSurface(host, parent));

    /// <summary>A fill that shows hover, pressed or checked is visible on every surface that hosts a control.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(true, true)]
    public void StateFillsAreSeparatedFromTheirSurface(bool dark, bool neutral = false)
    {
        Window host = Palette(PopupSurfaceTestHost.CreateContrastWindow(dark), neutral);
        try
        {
            double floor = dark ? DarkFillFloor : LightFillFloor;
            foreach (string fill in _layers.Concat(_roleFills).Concat(_fills))
            {
                foreach (string parent in _popupParents)
                {
                    Color surface = ParentSurface(host, parent);
                    double ratio = ShownColor.Contrast(Over(host, fill, surface), surface);
                    output.WriteLine($"{(dark ? "Dark" : "Light")} {fill} / {parent}: {ratio:F3}:1");
                    Assert.True(ratio >= floor, $"{fill} on {parent}: {ratio:F3}:1 < {floor}:1");
                }
            }
        }
        finally { host.Close(); }
    }

    /// <summary>Text and the selected label stay readable on every state fill.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(true, true)]
    public void TextIsReadableOnEveryStateFill(bool dark, bool neutral = false)
    {
        Window host = Palette(PopupSurfaceTestHost.CreateContrastWindow(dark), neutral);
        try
        {
            CheckText(host, popupSurfaces: true);
        }
        finally { host.Close(); }
    }

    /// <summary>Checks text on state fills. <paramref name="popupSurfaces"/> adds the popup parents and rows, so the host must load PopupSurfaceTokens.</summary>
    internal static void CheckText(Window host, bool popupSurfaces = false)
    {
        string[] parents = popupSurfaces ? _popupParents : _parents;
        // Fixed primary labels also paint checked choice glyphs and ordinary switch knobs.
        foreach ((string foreground, string[] fills) in new (string, string[])[]
        {
            ("Nvt.Button.PrimaryLabelBrush", ["NfcAccentBrush", "NfcAccentStrongBrush",
                "Nvt.Toggle.SelectedBrush", "Nvt.Toggle.SelectedPointerOverBrush", "Nvt.Toggle.SelectedPressedBrush",
                "Nvt.Toggle.SwitchOnBrush", "Nvt.Toggle.SwitchPointerOverBrush", "Nvt.Toggle.SwitchPressedBrush"]),
            ("Nvt.Toggle.KnobBrush", ["Nvt.Toggle.DangerFillBrush", "Nvt.Toggle.DangerFillPointerOverBrush", "Nvt.Toggle.DangerFillPressedBrush"]),
            ("NfcAccentStrongBrush", ["Nvt.Button.Accent.HoverFillBrush", "Nvt.Button.Accent.PressedFillBrush"]),
            ("NfcDangerTextStrongBrush", ["Nvt.Button.Danger.HoverFillBrush", "Nvt.Button.Danger.PressedFillBrush"]),
            ("NfcTextBrush", ["Nvt.Button.Neutral.HoverFillBrush", "Nvt.Button.Neutral.PressedFillBrush"]),
        })
            foreach (string fill in fills)
            {
                Color shownFill = Resolved(host, fill, "NfcSurfaceBrush");
                double ratio = ShownColor.Contrast(Over(host, foreground, shownFill), shownFill);
                Assert.True(ratio >= TextFloor, $"{foreground} on {fill}: {ratio:F6}:1 < {TextFloor}:1");
            }

        foreach (string fill in new[] { "NfcBorderBrush", "NfcTextDisabledBrush" })
        {
            Color shownFill = Resolved(host, fill, "NfcSurfaceBrush");
            double ratio = ShownColor.Contrast(Over(host, "Nvt.Toggle.KnobBrush", shownFill), shownFill);
            Assert.True(ratio >= GraphicFloor, $"White off/disabled knob on {fill}: {ratio:F6}:1 < {GraphicFloor}:1");
        }
        foreach ((string fill, string[] texts) in _layers.Concat(_roleFills).Select(layer => (layer, _textOnLayers))
            .Concat(_fills.Select(fill => (fill, _textOnFills)))
            .Concat(popupSurfaces ? _fluentRowLayers : []))
        {
            foreach (string parent in parents)
            {
                foreach (string text in texts)
                {
                    Color shownFill = Resolved(host, fill, parent);
                    double ratio = ShownColor.Contrast(Over(host, text, shownFill), shownFill);
                    Assert.True(ratio >= TextFloor, $"{text} on {fill} over {parent}: {ratio:F3}:1 < {TextFloor}:1");
                }
            }
        }
        foreach ((string fill, string label) in new[]
        {
            ("Nvt.Controls.SelectedBrush", "Nvt.Controls.SelectedForegroundBrush"),
            ("Nvt.Controls.SelectedPointerOverBrush", "Nvt.Controls.SelectedForegroundBrush"),
            ("Nvt.Controls.SelectedPressedBrush", "Nvt.Controls.SelectedForegroundBrush"),
        }.Concat(popupSurfaces ? _popupSelectedLabels : []))
        {
            foreach (string parent in parents)
            {
                Color shownFill = Resolved(host, fill, parent);
                double ratio = ShownColor.Contrast(Over(host, label, shownFill), shownFill);
                Assert.True(ratio >= TextFloor, $"Selected label on {fill} over {parent}: {ratio:F3}:1 < {TextFloor}:1");
            }
        }
    }

    /// <summary>With every tool accent, a near-white one included, text stays readable on all three selected fills of the neutral palette.</summary>
    [AvaloniaTheory]
    [InlineData("#5FA5FA", "#8FBFFB")]
    [InlineData("#53A6FF", "#86C0FF")]
    [InlineData("#82B11A", "#97CD1E")]
    [InlineData("#F2EFE6", "#FFFDF6")]
    public void NeutralDarkSelectedTextMeetsTheTextFloor(string accent, string strong)
    {
        Window host = PopupSurfaceTestHost.CreateContrastWindow(dark: true);
        try
        {
            host.Resources["NfcAccentBrush"] = new SolidColorBrush(Color.Parse(accent));
            host.Resources["NfcAccentStrongBrush"] = new SolidColorBrush(Color.Parse(strong));
            Palette(host, neutral: true);
            foreach (string fill in new[] { "Nvt.Controls.SelectedBrush", "Nvt.Controls.SelectedPointerOverBrush", "Nvt.Controls.SelectedPressedBrush" })
            {
                Color shownFill = Resolved(host, fill, "NfcSurfaceBrush");
                foreach (string text in _textOnFills.Append("Nvt.Controls.SelectedForegroundBrush"))
                {
                    double ratio = ShownColor.Contrast(Over(host, text, shownFill), shownFill);
                    output.WriteLine($"{accent} {text} on {fill}: {ratio:F3}:1");
                    Assert.True(ratio >= TextFloor, $"{accent}: {text} on {fill}: {ratio:F3}:1 < {TextFloor}:1");
                }
            }
            CheckText(host, popupSurfaces: true);

            // A selected tab: clearly lighter than #313235, with a readable label, indicator and focus ring.
            Color reference = Color.Parse("#313235");
            foreach (string fill in new[] { "Nvt.Tab.SelectedFillBrush", "Nvt.Tab.SelectedHoverFillBrush", "Nvt.Tab.SelectedPressedFillBrush" })
            {
                Color shownFill = Resolved(host, fill, "NfcSurfaceBrush");
                double lift = ShownColor.Contrast(shownFill, reference);
                output.WriteLine($"{accent} {fill} {shownFill} / #313235: {lift:F3}:1");
                Assert.True(shownFill.G > reference.G && lift >= TabLiftFloor, $"{accent}: {fill} {shownFill} / #313235: {lift:F3}:1");
                foreach ((string paint, double floor) in new[]
                {
                    ("NfcAccentStrongBrush", TextFloor), ("Nvt.Tab.SelectedTextBrush", TextFloor), ("Nvt.Tab.FocusBrush", GraphicFloor),
                })
                {
                    double ratio = ShownColor.Contrast(Over(host, paint, shownFill), shownFill);
                    output.WriteLine($"{accent} {paint} on {fill}: {ratio:F3}:1");
                    Assert.True(ratio >= floor, $"{accent}: {paint} on {fill}: {ratio:F3}:1 < {floor}:1");
                }
            }

            // A selected segment is filled with the application's accent and has a dark label.
            Assert.Equal(Color.Parse(accent), ChoiceTestHost.ResourceColor(host, "Nvt.Toggle.SelectedBrush"));
            Color label = ChoiceTestHost.ResourceColor(host, "Nvt.Toggle.SelectedLabelBrush");
            Assert.Equal(ChoiceTestHost.ResourceColor(host, "NfcAppBackgroundBrush"), label);
            foreach (string fill in new[] { "Nvt.Toggle.SelectedBrush", "Nvt.Toggle.SelectedPointerOverBrush", "Nvt.Toggle.SelectedPressedBrush" })
            {
                double ratio = ShownColor.Contrast(label, ChoiceTestHost.ResourceColor(host, fill));
                output.WriteLine($"{accent} segment label on {fill}: {ratio:F3}:1");
                Assert.True(ratio >= TextFloor, $"{accent}: segment label on {fill}: {ratio:F3}:1 < {TextFloor}:1");
            }
        }
        finally { host.Close(); }
    }

    /// <summary>The idle link underline is a graphic, so it keeps 3:1 on every fill a console row can have.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(true, true)]
    public void LinkUnderlineMeetsGraphicFloor(bool dark, bool neutral = false)
    {
        Window host = Palette(FormsTestHost.Create(new TextBlock { Text = "Contrast" }, dark), neutral);
        try
        {
            foreach (string background in new[] { "NfcSurfaceBrush", "NfcSurfaceSubtleBrush", "NfcAppBackgroundBrush", "NfcSelectionSurfaceBrush" })
            {
                Color surface = ParentSurface(host, background);
                double ratio = ShownColor.Contrast(Over(host, "Nvt.Console.LinkUnderlineBrush", surface), surface);
                output.WriteLine($"{(dark ? "Dark" : "Light")} underline / {background}: {ratio:F3}:1");
                Assert.True(ratio >= GraphicFloor, $"Underline on {background}: {ratio:F3}:1 < {GraphicFloor}:1");
            }
        }
        finally { host.Close(); }
    }

    /// <summary>The rest fill has the hover colour at zero alpha, so a hover transition never passes through white.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(true, true)]
    public void RestFillIsTheHoverColourAtZeroAlpha(bool dark, bool neutral = false)
    {
        Window host = Palette(FormsTestHost.Create(new TextBlock { Text = "Contrast" }, dark), neutral);
        try
        {
            Color rest = ChoiceTestHost.ResourceColor(host, "Nvt.Interaction.RestBrush");
            Color hover = ChoiceTestHost.ResourceColor(host, "Nvt.Interaction.HoverBrush");
            Assert.Equal(0, rest.A);
            Assert.Equal((hover.R, hover.G, hover.B), (rest.R, rest.G, rest.B));
        }
        finally { host.Close(); }
    }

    /// <summary>Every control that fades in a hover fill rests on that zero-alpha colour, not on transparent white.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(true, true)]
    public void HoverControlsRestOnTheZeroAlphaHoverColour(bool dark, bool neutral = false)
    {
        var ghost = new Button { Classes = { "actionGhost" }, Content = "Ghost" };
        var soft = new ToggleButton { Classes = { "toggleSoft" }, Content = "Soft" };
        var segment = new ToggleButton { Classes = { "toggleSegment" }, Content = "Segment" };
        var tab = new ToggleButton { Classes = { "toggleTab" }, Content = "Tab" };
        var menuItem = new MenuItem { Header = "Item" };
        var listItem = new ListBoxItem { Content = "Row" };
        var tabItem = new TabItem { Header = "Tab item" };
        var panel = new StackPanel { Children = { ghost, soft, segment, tab, menuItem, listItem, tabItem } };
        Window host = Palette(Create(panel, dark), neutral);
        try
        {
            Include(host, "ButtonStyles");
            Include(host, "ToggleStyles");
            Include(host, "TabStyles");
            Show(host);
            Color hover = ChoiceTestHost.ResourceColor(host, "Nvt.Interaction.HoverBrush");
            foreach ((string name, Control control) in new (string, Control)[]
            {
                ("actionGhost", ghost), ("toggleSoft", soft), ("toggleTab", tab),
                ("MenuItem", menuItem), ("ListBoxItem", listItem), ("TabItem", tabItem),
            })
            {
                Color rest = ChoiceTestHost.ColorOf(((TemplatedControl)control).Background);
                Assert.True(rest.A == 0, $"{name} rest alpha {rest.A}");
                Color targetHover = name == "actionGhost" ? ChoiceTestHost.ResourceColor(host, "Nvt.Button.Neutral.HoverFillBrush") : hover;
                Assert.True((rest.R, rest.G, rest.B) == (targetHover.R, targetHover.G, targetHover.B), $"{name} rest colour {rest}");
            }
            // A segment fades to the opaque subtle surface inside a group that paints the selection surface, so it rests on that surface at zero alpha.
            Color segmentRest = ChoiceTestHost.ColorOf(segment.Background);
            Color group = ChoiceTestHost.ResourceColor(host, "NfcSelectionSurfaceBrush");
            Assert.Equal(0, segmentRest.A);
            Assert.Equal((group.R, group.G, group.B), (segmentRest.R, segmentRest.G, segmentRest.B));
        }
        finally { host.Close(); }
    }

    /// <summary>A checked soft toggle draws an outline, so a checked toggle differs from a hovered one by more than colour.</summary>
    [AvaloniaFact]
    public void CheckedSoftToggleDrawsAnOutline()
    {
        var toggle = new ToggleButton { Classes = { "toggleSoft" }, Content = "Info", IsChecked = false };
        Window host = Create(new StackPanel { Children = { toggle } }, dark: true);
        try
        {
            Include(host, "ToggleStyles");
            Show(host);
            Border outline = Assert.Single(toggle.GetVisualDescendants().OfType<Border>(), part => part.Name == "ToggleCheckedOutline");
            Assert.False(outline.IsVisible);
            toggle.IsChecked = true;
            Flush(host);
            Assert.True(outline.IsVisible);
            Assert.Equal(new Thickness(1), outline.BorderThickness);
            ((IPseudoClasses)toggle.Classes).Set(":pointerover", true);
            Flush(host);
            Assert.Equal(new Thickness(2), outline.BorderThickness);
            Assert.Equal(ChoiceTestHost.ResourceColor(toggle, "NfcAccentStrongBrush"), ChoiceTestHost.ColorOf(outline.BorderBrush));
            ((IPseudoClasses)toggle.Classes).Set(":pointerover", false);
            Flush(host);
            Color surface = ParentSurface(toggle, "NfcSurfaceSubtleBrush");
            Border body = Assert.Single(toggle.GetVisualDescendants().OfType<Border>(), part => part.Name == "ToggleBody");
            Color shownBody = ShownColor.Over(body.Background, surface, ShownColor.ElementOpacity(body));
            Color shownOutline = ShownColor.Over(outline.BorderBrush, shownBody, ShownColor.ElementOpacity(outline));
            double ratio = ShownColor.Contrast(shownOutline, surface);
            output.WriteLine($"Dark checked outline / NfcSurfaceSubtleBrush: {ratio:F3}:1");
            Assert.True(ratio >= GraphicFloor, $"Checked outline on Nvt.Controls.SelectedBrush over NfcSurfaceSubtleBrush: {ratio:F3}:1 < {GraphicFloor}:1");
        }
        finally { host.Close(); }
    }

    /// <summary>Pressed is stronger than hover on every role, so a press never looks weaker than the pointer resting on the control.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(true, true)]
    public void PressedIsStrongerThanHoverOnEveryRole(bool dark, bool neutral = false)
    {
        Window host = Palette(FormsTestHost.Create(new TextBlock { Text = "Contrast" }, dark), neutral);
        try
        {
            foreach ((string role, string hover, string pressed, string surface) in new[]
            {
                ("Button neutral", "Nvt.Interaction.HoverFillBrush", "Nvt.Interaction.PressedFillBrush", "NfcSurfaceBrush"),
                ("Toggle, list, menu", "Nvt.Interaction.HoverBrush", "Nvt.Interaction.PressedBrush", "NfcSurfaceBrush"),
                ("Tab", "Nvt.Tab.HoverFillBrush", "Nvt.Tab.PressedFillBrush", "Nvt.Tab.StripBrush"),
                ("Form field", "Nvt.Form.HoverFillBrush", "Nvt.Form.PressedFillBrush", "NfcSurfaceBrush"),
                ("Choice row", "NfcSelectionSurfaceBrush", "Nvt.Interaction.PressedFillBrush", "NfcSurfaceSubtleBrush"),
                ("Expander header", "NfcSelectionSurfaceBrush", "Nvt.Controls.ExpanderPressedBrush", "NfcSurfaceSubtleBrush"),
            })
            {
                Color under = ParentSurface(host, surface);
                double hoverRatio = ShownColor.Contrast(Over(host, hover, under), under);
                double pressedRatio = ShownColor.Contrast(Over(host, pressed, under), under);
                output.WriteLine($"{(dark ? "Dark" : "Light")} {role}: hover {hoverRatio:F3}:1, pressed {pressedRatio:F3}:1");
                Assert.True(pressedRatio > hoverRatio, $"{role}: pressed {pressedRatio:F3}:1 is not stronger than hover {hoverRatio:F3}:1");
            }
        }
        finally { host.Close(); }
    }
}
