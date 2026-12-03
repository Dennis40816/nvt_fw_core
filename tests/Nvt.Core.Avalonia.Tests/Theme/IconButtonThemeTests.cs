// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Nvt.Core.Avalonia.Theme;
using Xunit;
using static Nvt.Core.Avalonia.Tests.Theme.ButtonThemeTests;
using static Nvt.Core.Avalonia.Tests.Toggle.ToggleTestHost;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>Exercises icon tone precedence, modifiers, exclusions and the beginning of a hover fade.</summary>
public sealed class IconButtonThemeTests
{
    /// <summary>Explicit tones win over every role combination and Default restores the class fallback.</summary>
    [AvaloniaTheory]
    [InlineData("")]
    [InlineData("actionGhost")]
    [InlineData("actionNeutral")]
    [InlineData("actionPrimary")]
    [InlineData("actionDanger")]
    [InlineData("actionGhost actionDanger")]
    public void TonePrecedenceAppliesToEveryEnabledAndDisabledState(string role)
    {
        foreach (bool dark in new[] { false, true })
            foreach (bool toggle in new[] { false, true })
            {
                Button button = CreateButton("actionIconButton", role, toggle, new TextBlock { Text = "+" });
                Window host = CreateHost(button, dark);
                try
                {
                    ButtonThemeTests.Show(host);
                    foreach (ButtonToneKind tone in new[] { ButtonToneKind.Accent, ButtonToneKind.Danger, ButtonToneKind.Neutral, ButtonToneKind.Default })
                    {
                        ButtonTone.SetTone(button, tone);
                        string name = tone == ButtonToneKind.Default
                            ? role.Contains("actionDanger", StringComparison.Ordinal) ? "Danger" : "Accent" : tone.ToString();
                        string restLabel = name == "Danger" ? "NfcDangerTextBrush" : name == "Accent" ? "NfcAccentBrush" : "NfcTextBrush";
                        string strongLabel = name == "Danger" ? "NfcDangerTextStrongBrush" : name == "Accent" ? "NfcAccentStrongBrush" : "NfcTextBrush";
                        foreach (string state in new[] { "rest", "hover", "flyout", "pressed", "disabled", "disabledHover", "disabledPressed" })
                        {
                            ButtonThemeTests.SetState(button, state);
                            ((IPseudoClasses)button.Classes).Set(":flyout-open", state == "flyout");
                            bool disabled = !button.IsEnabled;
                            bool hover = state is "hover" or "flyout";
                            string fill = state == "pressed" ? "PressedFillBrush" : hover ? "HoverFillBrush" : "RestBrush";
                            string border = state == "pressed" ? "PressedBorderBrush" : hover ? "HoverBorderBrush" : "RestBrush";
                            AssertBrush(button, disabled ? "Transparent" : $"Nvt.Button.{name}.{fill}", button.Background);
                            AssertBrush(button, disabled ? "Transparent" : $"Nvt.Button.{name}.{border}", button.BorderBrush);
                            AssertBrush(button, disabled ? "NfcTextDisabledBrush" : hover || state == "pressed" ? strongLabel : restLabel, button.Foreground);
                            Assert.Equal(new Thickness(1), button.BorderThickness);
                            Assert.Equal(1, button.Opacity);
                        }
                        if (toggle)
                            foreach (string state in new[] { "checked", "checkedHover", "checkedPressed" })
                            {
                                ButtonThemeTests.SetState(button, state);
                                var expected = ExpectedColors(role.Contains("actionGhost", StringComparison.Ordinal) ? "actionGhost" : role, state, dark);
                                AssertBrush(button, expected.Background, button.Background);
                                AssertBrush(button, expected.Border, button.BorderBrush);
                                AssertBrush(button, expected.Foreground, button.Foreground);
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
    [InlineData("actionGhost flat", "actionGhost flat", 0)]
    [InlineData("floating", "", 999)]
    [InlineData("actionGhost floating", "actionGhost", 999)]
    [InlineData("actionDanger floating", "actionDanger", 999)]
    [InlineData("actionPrimary floating", "actionPrimary", 999)]
    public void ExcludedClassesKeepTheirPreviousStates(string classes, string role, double radius)
    {
        foreach (bool dark in new[] { false, true })
            foreach (bool toggle in new[] { false, true })
            {
                Button button = CreateButton("actionIconButton", classes + " small backed", toggle, new TextBlock());
                ButtonTone.SetTone(button, ButtonToneKind.Danger);
                Window host = CreateHost(button, dark);
                try
                {
                    ButtonThemeTests.Show(host);
                    Assert.Equal(new Size(32, 32), button.Bounds.Size);
                    Assert.Equal(new CornerRadius(radius), button.CornerRadius);
                    foreach (string state in new[] { "rest", "hover", "pressed", "disabled", "checked", "checkedHover", "checkedPressed" })
                    {
                        if (!toggle && state.StartsWith("checked", StringComparison.Ordinal)) continue;
                        ButtonThemeTests.SetState(button, state);
                        var expected = ExpectedColors(role, state, dark);
                        AssertBrush(button, expected.Background, button.Background);
                        AssertBrush(button, expected.Border, button.BorderBrush);
                        AssertBrush(button, expected.Foreground, button.Foreground);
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
    [InlineData(ButtonToneKind.Accent)]
    [InlineData(ButtonToneKind.Danger)]
    [InlineData(ButtonToneKind.Neutral)]
    public void HoverFadeStartsWithTheTargetHue(ButtonToneKind tone)
    {
        foreach (bool dark in new[] { false, true })
            foreach (bool toggle in new[] { false, true })
            {
                Button button = CreateButton("actionIconButton", "", toggle, new TextBlock());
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
                }
                finally { host.Close(); }
            }
    }
}
