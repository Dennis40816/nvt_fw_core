// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Nvt.Core.Avalonia.Theme;
using Xunit;
using static Nvt.Core.Avalonia.Tests.Theme.ButtonThemeTests;
using static Nvt.Core.Avalonia.Tests.Toggle.ToggleTestHost;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Exercises shared icon and text tones, modifiers, exclusions and the beginning of a hover fade.</summary>
public sealed class IconButtonThemeTests
{
    /// <summary>Explicit tones win over every role combination and Default restores the class fallback.</summary>
    [AvaloniaTheory]
    [InlineData("actionIconButton", "")]
    [InlineData("actionIconButton", "actionGhost")]
    [InlineData("actionIconButton", "actionNeutral")]
    [InlineData("actionIconButton", "actionPrimary")]
    [InlineData("actionIconButton", "actionDanger")]
    [InlineData("actionIconButton", "actionGhost actionDanger")]
    [InlineData("", "actionPrimary")]
    [InlineData("", "actionNeutral")]
    [InlineData("", "actionDanger")]
    [InlineData("", "actionGhost")]
    [InlineData("", "chipAction")]
    [InlineData("", "chipAction actionPrimary")]
    [InlineData("", "chipAction actionNeutral")]
    [InlineData("", "chipAction actionDanger")]
    [InlineData("", "actionPrimary actionGhost")]
    [InlineData("", "actionDanger actionGhost")]
    public void TonePrecedenceAppliesToEveryEnabledAndDisabledState(string primitive, string role)
    {
        foreach (bool dark in new[] { false, true })
            foreach (bool toggle in new[] { false, true })
            {
                Button button = CreateButton(primitive, role, toggle, new TextBlock { Text = "+" });
                Window host = CreateHost(button, dark);
                try
                {
                    ButtonThemeTests.Show(host);
                    foreach (ButtonToneKind tone in new[] { ButtonToneKind.Accent, ButtonToneKind.Danger, ButtonToneKind.Neutral, ButtonToneKind.Default })
                    {
                        ButtonTone.SetTone(button, tone);
                        string name = tone == ButtonToneKind.Default
                            ? primitive.Length == 0 && (role.Contains("actionGhost", StringComparison.Ordinal) || role.Contains("actionNeutral", StringComparison.Ordinal) || role == "chipAction") ? "Neutral"
                                : role.Contains("actionDanger", StringComparison.Ordinal) ? "Danger" : "Accent" : tone.ToString();
                        string restLabel = primitive.Length == 0 && role.Contains("actionGhost", StringComparison.Ordinal) && name == "Neutral" ? "NfcTextSecondaryBrush" : name == "Danger" ? "NfcDangerTextBrush" : name == "Accent" ? "NfcAccentBrush" : "NfcTextBrush";
                        string strongLabel = name == "Danger" ? "NfcDangerTextStrongBrush" : name == "Accent" ? "NfcAccentStrongBrush" : "NfcTextBrush";
                        foreach (string state in new[] { "rest", "hover", "flyout", "pressed", "disabled", "disabledHover", "disabledPressed",
                            "checked", "checkedHover", "checkedPressed", "disabledChecked", "disabledCheckedHover", "disabledCheckedPressed" })
                        {
                            bool selected = state.Contains("checked", StringComparison.OrdinalIgnoreCase);
                            if (selected && !toggle) continue;
                            ButtonThemeTests.SetState(button, state);
                            ((IPseudoClasses)button.Classes).Set(":flyout-open", state == "flyout");
                            (string Background, string Border, string Foreground) expected;
                            if (selected)
                            {
                                string selectedRole = role.Contains("actionGhost", StringComparison.Ordinal) ? "actionGhost"
                                    : role.Contains("actionDanger", StringComparison.Ordinal) ? "actionDanger" : role;
                                expected = ExpectedColors(selectedRole, state, dark);
                            }
                            else
                            {
                                bool disabled = !button.IsEnabled;
                                bool hover = state is "hover" or "flyout";
                                string fill = state == "pressed" ? "PressedFillBrush" : hover ? "HoverFillBrush" : "RestBrush";
                                string border = state == "pressed" ? "PressedBorderBrush" : hover ? "HoverBorderBrush" : "RestBrush";
                                expected = (disabled ? "Transparent" : $"Nvt.Button.{name}.{fill}",
                                    disabled ? "Transparent" : $"Nvt.Button.{name}.{border}",
                                    disabled ? "NfcTextDisabledBrush" : hover || state == "pressed" ? strongLabel : restLabel);
                            }
                            AssertBrush(button, expected.Background, button.Background);
                            AssertBrush(button, expected.Border, button.BorderBrush);
                            AssertBrush(button, expected.Foreground, button.Foreground);
                            Assert.Equal(new CornerRadius(primitive.Length == 0 ? 999 : 6), button.CornerRadius);
                            Assert.Equal(button.CornerRadius, Assert.Single(button.GetVisualDescendants().OfType<Border>(),
                                border => border.Name == "RoleBorder").CornerRadius);
                            Assert.Equal(new Thickness(1), button.BorderThickness);
                            Assert.Equal(1, button.Opacity);
                        }
                    }
                }
                finally { host.Close(); }
            }
    }

    /// <summary>Small uses a live size token; backed only paints the resting surface.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SmallAndBackedComposeWithoutOverridingInteraction(bool toggle)
    {
        foreach (bool dark in new[] { false, true })
        {
            Button button = CreateButton("actionIconButton", "small backed", toggle, new TextBlock { Text = "+" });
            Window host = CreateHost(button, dark);
            try
            {
                ButtonThemeTests.Show(host);
                Assert.Equal(new Size(26, 26), button.Bounds.Size);
                Assert.Equal(26, button.MinWidth);
                Assert.Equal(26, button.MinHeight);
                AssertBrush(button, "NfcSurfaceBrush", button.Background);
                AssertBrush(button, "Nvt.Button.Accent.RestBrush", button.BorderBrush);
                ButtonThemeTests.SetState(button, "hover");
                AssertBrush(button, "Nvt.Button.Accent.HoverFillBrush", button.Background);
                ButtonThemeTests.SetState(button, "pressed");
                AssertBrush(button, "Nvt.Button.Accent.PressedFillBrush", button.Background);
                ButtonThemeTests.SetState(button, "disabled");
                AssertBrush(button, "Transparent", button.Background);
                host.Resources["Nvt.Button.SmallIconSize"] = 28d;
                host.UpdateLayout();
                Assert.Equal(new Size(28, 28), button.Bounds.Size);
            }
            finally { host.Close(); }
        }
    }

    /// <summary>Flat ghosts and floating buttons retain their old colors and geometry, even with new modifiers.</summary>
    [AvaloniaTheory]
    [InlineData("actionIconButton", "actionGhost flat", "actionGhost flat", 0)]
    [InlineData("", "actionGhost flat", "actionGhost flat", 0)]
    [InlineData("", "actionGhost floating", "actionGhost", 999)]
    [InlineData("", "chipAction floating", "chipAction", 999)]
    [InlineData("actionIconButton", "floating", "", 999)]
    [InlineData("actionIconButton", "actionGhost consoleSearchFlag", "actionGhost", 999)]
    [InlineData("actionIconButton", "actionGhost floating", "actionGhost", 999)]
    [InlineData("actionIconButton", "actionDanger floating", "actionDanger", 999)]
    [InlineData("actionIconButton", "actionPrimary floating", "actionPrimary", 999)]
    [InlineData("", "actionPrimary floating", "actionPrimary", 999)]
    [InlineData("", "actionNeutral floating", "actionNeutral", 999)]
    [InlineData("", "actionDanger floating", "actionDanger", 999)]
    public void ExcludedClassesKeepTheirPreviousStates(string primitive, string classes, string role, double radius)
    {
        foreach (bool dark in new[] { false, true })
            foreach (bool toggle in new[] { false, true })
            {
                Button button = CreateButton(primitive, classes + " small backed", toggle, new TextBlock());
                ButtonTone.SetTone(button, ButtonToneKind.Danger);
                Window host = CreateHost(button, dark);
                try
                {
                    ButtonThemeTests.Show(host);
                    Assert.Equal(32, button.Bounds.Height);
                    if (primitive.Length != 0) Assert.Equal(32, button.Bounds.Width);
                    Assert.Equal(new Thickness(primitive.Length == 0 ? 14 : 0, 0), button.Padding);
                    Assert.Equal(new CornerRadius(radius), button.CornerRadius);
                    foreach (string state in new[] { "rest", "hover", "pressed", "disabled", "disabledHover", "disabledPressed", "checked", "checkedHover", "checkedPressed", "disabledChecked", "disabledCheckedHover", "disabledCheckedPressed" })
                    {
                        if (!toggle && state.Contains("checked", StringComparison.OrdinalIgnoreCase)) continue;
                        ButtonThemeTests.SetState(button, state);
                        Assert.Equal(new CornerRadius(radius), button.CornerRadius);
                        Assert.Equal(button.CornerRadius, Assert.Single(button.GetVisualDescendants().OfType<Border>(),
                            border => border.Name == "RoleBorder").CornerRadius);
                        var expected = ExpectedColors(role, state, dark, legacy: true);
                        AssertBrush(button, expected.Background, button.Background);
                        AssertBrush(button, expected.Border, button.BorderBrush);
                        AssertBrush(button, expected.Foreground, button.Foreground);
                        Assert.Equal(role == "actionPrimary" && button.IsEnabled && state.Contains("Pressed", StringComparison.OrdinalIgnoreCase),
                            Assert.Single(button.GetVisualDescendants().OfType<Border>(), border => border.Name == "PrimaryPressedBorder").IsVisible);
                    }
                }
                finally { host.Close(); }
            }
    }

    /// <summary>The separate toggleIcon role ignores the new icon modifiers and attached tone.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToggleIconKeepsItsOwnLook(bool dark)
    {
        var button = new ToggleButton { Classes = { "toggleIcon", "actionIconButton" } };
        Window host = Create(button, dark);
        try
        {
            Toggle.ToggleTestHost.Show(host);
            var before = (button.Background, button.BorderBrush, button.Foreground, button.Bounds.Size, button.CornerRadius);
            button.Classes.AddRange(["small", "backed"]);
            ButtonTone.SetTone(button, ButtonToneKind.Danger);
            Flush(host);
            Assert.Equal(before, (button.Background, button.BorderBrush, button.Foreground, button.Bounds.Size, button.CornerRadius));
        }
        finally { host.Close(); }
    }

    /// <summary>At fade start, the actual animated background already has the hover target's RGB at alpha zero.</summary>
    [AvaloniaTheory]
    [InlineData("actionIconButton", ButtonToneKind.Accent)]
    [InlineData("actionIconButton", ButtonToneKind.Danger)]
    [InlineData("actionIconButton", ButtonToneKind.Neutral)]
    [InlineData("actionPrimary", ButtonToneKind.Accent)]
    [InlineData("actionNeutral", ButtonToneKind.Neutral)]
    [InlineData("actionDanger", ButtonToneKind.Danger)]
    [InlineData("actionGhost", ButtonToneKind.Neutral)]
    [InlineData("chipAction", ButtonToneKind.Neutral)]
    public void HoverFadeStartsWithTheTargetHue(string role, ButtonToneKind tone)
    {
        foreach (bool dark in new[] { false, true })
            foreach (bool toggle in new[] { false, true })
            {
                Button button = CreateButton("", role, toggle, new TextBlock());
                ButtonTone.SetTone(button, tone);
                Window host = CreateHost(button, dark);
                host.Classes.Remove("reducedMotion");
                try
                {
                    ButtonThemeTests.Show(host);
                    Assert.Contains(button.Transitions!, transition => transition is BrushTransition brush &&
                        brush.Property == TemplatedControl.BackgroundProperty && brush.Duration == TimeSpan.FromMilliseconds(120));
                    Color target = ResourceColor(button, $"Nvt.Button.{tone}.HoverFillBrush");
                    ButtonThemeTests.SetState(button, "hover");
                    Color start = ColorOf(button.Background);
                    Assert.Equal(0, start.A);
                    Assert.Equal((target.R, target.G, target.B), (start.R, start.G, start.B));
                    Assert.Equal(target, ColorOf(button.GetBaseValue(TemplatedControl.BackgroundProperty).Value));
                    Assert.Equal(ResourceColor(button, $"Nvt.Button.{tone}.RestBrush"), ColorOf(button.BorderBrush));
                    Assert.Equal(ResourceColor(button, $"Nvt.Button.{tone}.HoverBorderBrush"),
                        ColorOf(button.GetBaseValue(TemplatedControl.BorderBrushProperty).Value));
                }
                finally { host.Close(); }
            }
    }
}
