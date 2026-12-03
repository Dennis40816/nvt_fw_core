// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.VisualTree;
using Nvt.Core.Avalonia.Theme;
using Xunit;
using static Nvt.Core.Avalonia.Tests.Theme.ButtonThemeTests;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Pins selection and the original color cascade for excluded text-role combinations.</summary>
public sealed class TextButtonRoleTests
{
    private static readonly string[] _roles = ["actionPrimary", "actionNeutral", "actionDanger"];
    private static readonly string[] _modifiers = ["actionGhost flat", "chipAction", "toggleTab", "toggleSegment", "toggleIcon", "floating"];
    private static readonly bool[] _variants = [false, true];
    private static readonly string[] _states = ["rest", "hover", "pressed", "checked", "checkedHover", "checkedPressed",
        "disabled", "disabledHover", "disabledPressed", "disabledChecked", "disabledCheckedHover", "disabledCheckedPressed"];
    private static readonly string[] _selectedStates = ["checked", "checkedHover", "checkedPressed",
        "disabledChecked", "disabledCheckedHover", "disabledCheckedPressed"];
    private static readonly (string Role, bool Toggle)[] _selections = [("chipAction active", false), ("chipAction active", true),
        ("chipAction active actionIconButton", false), ("chipAction active actionIconButton", true),
        ("chipAction", true), ("actionGhost", true), ("actionGhost flat active", false),
        ("actionGhost flat active", true), ("actionGhost flat", true)];

    /// <summary>Covers composite roles, both controls and themes, with and without toggle styles.</summary>
    public static IEnumerable<object[]> CompositeCases() =>
        from role in _roles
        from modifier in _modifiers
        from dark in _variants
        from toggle in _variants
        from includeToggles in _variants
        select new object[] { role, modifier, dark, toggle, includeToggles };

    /// <summary>Unselected composite chips use text states; selected chips and excluded combinations keep origin/main.</summary>
    [AvaloniaTheory]
    [MemberData(nameof(CompositeCases))]
    public void CompositeRolesResolveTextOrOriginalStates(string role, string modifier, bool dark, bool toggle, bool includeToggles)
    {
        Button button = CreateButton("", $"{role} {modifier}", toggle, new TextBlock());
        ButtonTone.SetTone(button, ButtonToneKind.Neutral);
        Window host = CreateHost(button, dark);
        var uri = new Uri("avares://Nvt.Core.Avalonia/Theme/ToggleStyles.axaml");
        host.Styles.AddRange(includeToggles ? [new StyleInclude(uri) { Source = uri }] : []);
        try
        {
            button.Transitions = null;
            Show(host);
            bool flat = modifier == "actionGhost flat";
            bool ownToggle = toggle && includeToggles && modifier is "toggleTab" or "toggleSegment" or "toggleIcon";
            Assert.True(button.TryFindResource("Nvt.Shape.ControlCornerRadius", out object? toggleRadius));
            CornerRadius radius = ownToggle ? Assert.IsType<CornerRadius>(toggleRadius) : new CornerRadius(flat ? 0 : 999);
            Border[] overlays = [.. button.GetVisualDescendants().OfType<Border>().Where(frame => frame.Name == "PrimaryPressedBorder")];
            Assert.Equal(ownToggle ? 0 : 1, overlays.Length);
            Assert.All(_states.Where(state => toggle || !state.Contains("checked", StringComparison.OrdinalIgnoreCase)), state =>
            {
                SetState(button, state);
                var expected = CompositeColors(role, modifier, state, dark, ownToggle);
                AssertBrush(button, expected.Background, button.Background);
                AssertBrush(button, expected.Border, button.BorderBrush);
                AssertBrush(button, expected.Foreground, button.Foreground);
                Assert.Equal(1, button.Opacity);
                Assert.Equal(radius, button.CornerRadius);
                Assert.Equal(new Thickness(ownToggle || flat ? 0 : 1), button.BorderThickness);
                Assert.All(overlays, frame => Assert.Equal(role == "actionPrimary" && (modifier != "chipAction" || state.Contains("checked", StringComparison.OrdinalIgnoreCase)) && button.IsEnabled &&
                    state.Contains("pressed", StringComparison.OrdinalIgnoreCase), frame.IsVisible));
            });
        }
        finally { host.Close(); }
    }

    /// <summary>Covers selected and disabled selection states with every explicit tone and the default.</summary>
    public static IEnumerable<object[]> SelectionCases() =>
        from sample in _selections
        from dark in _variants
        from tone in Enum.GetValues<ButtonToneKind>()
        select new object[] { sample.Role, sample.Toggle, dark, tone };

    /// <summary>Explicit tones leave active chips and checked ghosts/chips in their original selected states.</summary>
    [AvaloniaTheory]
    [MemberData(nameof(SelectionCases))]
    public void SelectionKeepsOriginalColorsWithEveryTone(string role, bool toggle, bool dark, ButtonToneKind tone)
    {
        Button button = CreateButton("", role, toggle, new TextBlock());
        ButtonTone.SetTone(button, tone);
        Window host = CreateHost(button, dark);
        try
        {
            Show(host);
            bool activeChip = role.StartsWith("chipAction active", StringComparison.Ordinal);
            Assert.All(activeChip ? _states : _selectedStates, state =>
            {
                SetState(button, state);
                var expected = ExpectedColors(activeChip ? "chipAction active" : role, state, dark);
                AssertBrush(button, expected.Background, button.Background);
                AssertBrush(button, expected.Border, button.BorderBrush);
                AssertBrush(button, expected.Foreground, button.Foreground);
                Assert.Equal(1, button.Opacity);
            });
        }
        finally { host.Close(); }
    }

    private static (string Background, string Border, string Foreground) CompositeColors(
        string role, string modifier, string state, bool dark, bool ownToggle)
    {
        bool flat = modifier == "actionGhost flat";
        if (modifier == "chipAction" && !state.Contains("checked", StringComparison.OrdinalIgnoreCase))
            return ExpectedColors("actionNeutral", state, dark);
        var expected = ExpectedColors(flat ? modifier : role, state, dark, legacy: true);
        if (!ownToggle) return (expected.Background, flat ? "Transparent" : expected.Border, expected.Foreground);

        bool disabled = state.StartsWith("disabled", StringComparison.Ordinal);
        bool selected = state.Contains("checked", StringComparison.OrdinalIgnoreCase);
        bool pressed = state.Contains("pressed", StringComparison.OrdinalIgnoreCase);
        bool hover = state.Contains("hover", StringComparison.OrdinalIgnoreCase);
        // Toggle styles follow button styles and own all three colors, including their transparent border.
        return (disabled ? selected ? "NfcSelectionSurfaceBrush" : "NfcSurfaceSubtleBrush"
            : selected ? pressed ? "Nvt.Toggle.SelectedPressedBrush" : hover ? "Nvt.Toggle.SelectedPointerOverBrush" : "Nvt.Toggle.SelectedBrush"
            : pressed ? modifier == "toggleTab" ? "Nvt.Interaction.PressedBrush" : "Nvt.Interaction.PressedFillBrush"
            : hover ? modifier == "toggleTab" ? "Nvt.Interaction.HoverBrush" : modifier == "toggleIcon" ? "Nvt.Interaction.HoverFillBrush" : "NfcSurfaceSubtleBrush"
            : modifier == "toggleTab" ? "Nvt.Toggle.RestBrush" : modifier == "toggleIcon" ? "NfcSurfaceSubtleBrush" : "Nvt.Toggle.SegmentRestBrush",
            "Nvt.Toggle.TransparentBrush",
            disabled ? "NfcTextDisabledBrush" : selected ? "Nvt.Toggle.SelectedLabelBrush"
            : pressed ? "NfcTextStrongBrush" : hover ? "NfcTextBrush" : "NfcTextSecondaryBrush");
    }
}
