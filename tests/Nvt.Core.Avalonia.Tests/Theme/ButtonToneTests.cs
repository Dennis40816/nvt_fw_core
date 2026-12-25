// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Xunit;
using static Nvt.Core.Avalonia.Tests.Toggle.ToggleTestHost;
using Kind = Nvt.Core.Avalonia.Theme.ButtonToneKind;
using Tone = Nvt.Core.Avalonia.Theme.ButtonTone;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>A compiled style that selects on the attached tone.</summary>
public sealed partial class ButtonToneSelectorSample : StackPanel
{
    /// <summary>Loads the compiled markup.</summary>
    public ButtonToneSelectorSample() => InitializeComponent();
}

/// <summary>Pins the derived button tone brushes and the attached tone override.</summary>
[Collection(nameof(RestFillIsolation))]
public sealed class ButtonToneTests(ITestOutputHelper output)
{
    private const double TextFloor = 4.5;
    private const double FillFloor = 1.25;

    // Tone name, blend target, label on the hover and pressed fills.
    private static readonly (string Name, string Target, string StrongLabel)[] _tones =
    [
        ("Accent", "NfcAccentBrush", "NfcAccentStrongBrush"),
        ("Danger", "NfcDangerTextBrush", "NfcDangerTextStrongBrush"),
        ("Neutral", "NfcTextBrush", "NfcTextBrush"),
    ];

    private static readonly string[] _tools = ["NFC", "NFH", "NFU"];
    private static readonly bool[] _themes = [false, true];

    private static readonly string[] _parents = ["NfcSurfaceBrush", "NfcSurfaceSubtleBrush"];

    public static IEnumerable<object[]> Variants() =>
        from tool in _tools
        from dark in _themes
        select new object[] { tool, dark };

    public static IEnumerable<object[]> ContrastVariants() =>
        Variants().Concat([new object[] { "Default", false }, new object[] { "Default", true }]);

    /// <summary>Hover and pressed fills are visible steps, and every label stays readable.</summary>
    [AvaloniaTheory]
    [MemberData(nameof(ContrastVariants))]
    public void ToneFillsAreVisibleAndLabelsReadable(string tool, bool dark)
    {
        using var scope = tool == "Default" ? null : new AccentSelectionScope(tool, dark);
        var consumer = new StackPanel();
        Window host = scope?.Show(consumer) ?? ButtonThemeTests.CreateHost(consumer, dark);
        try
        {
            ButtonThemeTests.Show(host);
            var failures = new List<string>();
            void Check(string name, Color first, Color second, double floor)
            {
                double ratio = ShownColor.Contrast(first, second);
                string line = $"{tool} {(dark ? "Dark" : "Light")} {name}: {ratio:F3}:1 (floor {floor}:1)";
                output.WriteLine(line);
                if (ratio < floor) failures.Add(line);
            }

            foreach ((string tone, string target, string strong) in _tones)
            {
                Color hover = ResourceColor(consumer, $"Nvt.Button.{tone}.HoverFillBrush");
                Color pressed = ResourceColor(consumer, $"Nvt.Button.{tone}.PressedFillBrush");
                foreach (string parent in _parents)
                {
                    Color surface = ResourceColor(consumer, parent);
                    Check($"{tone} hover fill / {parent}", hover, surface, FillFloor);
                    Assert.True(ShownColor.Contrast(pressed, surface) > ShownColor.Contrast(hover, surface), $"{tone} pressed on {parent}");
                    Check($"{tone} rest label / {parent}", ResourceColor(consumer, target), surface, TextFloor);
                }

                Color label = ResourceColor(consumer, strong);
                Check($"{tone} label / hover fill", label, hover, TextFloor);
                Check($"{tone} label / pressed fill", label, pressed, TextFloor);
            }

            foreach (string role in new[] { "actionPrimary", "actionNeutral", "actionDanger", "actionGhost", "chipAction" })
                foreach (Kind tone in Enum.GetValues<Kind>())
                    foreach (bool toggle in _themes)
                    {
                        Button button = ButtonThemeTests.CreateButton("", role, toggle, new TextBlock());
                        Tone.SetTone(button, tone);
                        consumer.Children.Add(button);
                        host.UpdateLayout();
                        foreach (string state in new[] { "rest", "hover", "pressed" })
                        {
                            ButtonThemeTests.SetState(button, state);
                            foreach (string parent in _parents)
                            {
                                Color fill = ShownColor.Over(button.Background, ResourceColor(button, parent));
                                Check($"{role} {tone} {(toggle ? "ToggleButton" : "Button")} {state} on {parent}",
                                    ShownColor.Over(button.Foreground, fill), fill, TextFloor);
                            }
                        }
                    }

            Assert.Empty(failures);
        }
        finally { host.Close(); }
    }

    /// <summary>
    /// In the neutral Dark palette a floating primary or danger button keeps a readable label and a visible boundary with every accent,
    /// and a pressed primary one is darker than a hovered and a resting one. A disabled button keeps a 3:1 label.
    /// </summary>
    [AvaloniaTheory]
    [MemberData(nameof(SelectionProminenceTests.Accents), MemberType = typeof(SelectionProminenceTests))]
    public void NeutralFloatingButtonsStayReadableAndDarkenWhenPressed(string accent, string strong, string surface, string subtle)
    {
        using var scope = new AccentSelectionScope("NFC", dark: true);
        SelectionProminenceTests.UseNeutral(accent, strong, surface, subtle);
        var consumer = new StackPanel();
        Window host = scope.Show(consumer);
        var failures = new List<string>();
        void Check(string name, Color first, Color second, double floor)
        {
            double ratio = ShownColor.Contrast(first, second);
            string line = $"{accent} {name}: {first} on {second} {ratio:F3}:1 (floor {floor}:1)";
            output.WriteLine(line);
            if (ratio < floor) failures.Add(line);
        }

        foreach (string role in new[] { "actionPrimary floating", "actionDanger floating" })
            foreach (bool toggle in _themes)
            {
                Button button = ButtonThemeTests.CreateButton("", role, toggle, new TextBlock { Text = "Run" });
                consumer.Children.Add(button);
                host.UpdateLayout();
                Border body = button.GetVisualDescendants().OfType<Border>().Single(part => part.Name == "RoleBorder");
                var fills = new Dictionary<string, Color>();
                foreach (string state in new[] { "rest", "hover", "pressed", "disabled" })
                {
                    ButtonThemeTests.SetState(button, state);
                    Flush(host);
                    string name = $"{role} {(toggle ? "ToggleButton" : "Button")} {state}";
                    foreach (string parent in _parents)
                    {
                        Color back = ResourceColor(button, parent);
                        Color fill = fills[state] = ShownColor.Over(body.Background!, back);
                        Color edge = ShownColor.Over(body.BorderBrush!, fill);
                        Check($"{name} label on {parent}", ShownColor.Over(button.Foreground!, fill), fill,
                            state == "disabled" ? 3 : TextFloor);
                        // A disabled control has no boundary floor.
                        if (state != "disabled")
                            Check($"{name} boundary on {parent}",
                                ShownColor.Contrast(edge, back) > ShownColor.Contrast(fill, back) ? edge : fill, back, 3);
                    }
                }

                if (!role.StartsWith("actionPrimary", StringComparison.Ordinal)) continue;
                double Light(string state) => ShownColor.Contrast(fills[state], Colors.Black);
                Assert.True(Light("pressed") < Light("rest") && Light("rest") < Light("hover"), $"{accent} {role} order");
                Check($"{role} pressed against hover", fills["pressed"], fills["hover"], 1.2);
                ButtonThemeTests.SetState(button, "pressed");
                Flush(host);
                Border ring = button.GetVisualDescendants().OfType<Border>().Single(part => part.Name == "PrimaryPressedBorder");
                Assert.Equal(fills["pressed"], ShownColor.Over(ring.BorderBrush!, fills["pressed"]));
            }

        Assert.Empty(failures);
    }

    /// <summary>Every tone brush is its surface blend, and rest is the hover fill at alpha zero.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToneBrushesBlendTheSurfaceTowardTheTone(bool dark)
    {
        using var scope = new AccentSelectionScope("NFC", dark);
        var consumer = new Border();
        scope.Show(consumer);
        AssertBlends(consumer, dark);
    }

    /// <summary>An application accent override reaches the Accent tone in both variants, also after a switch.</summary>
    [AvaloniaTheory]
    [MemberData(nameof(Variants))]
    public void ApplicationAccentReachesToneBrushesAcrossVariants(string tool, bool dark)
    {
        using var scope = new AccentSelectionScope(tool, dark);
        var consumer = new Border();
        Window host = scope.Show(consumer);
        foreach (bool variant in new[] { dark, !dark, dark })
        {
            scope.SetVariant(variant);
            Flush(host);
            Assert.Equal(AccentSelectionScope.Palette(tool, variant)["NfcAccentBrush"], ResourceColor(consumer, "NfcAccentBrush"));
            AssertBlends(consumer, variant);
        }
    }

    /// <summary>A compiled selector on the attached tone applies to the matching button and un-applies again.</summary>
    [AvaloniaFact]
    public void ToneSelectorAppliesAndUnapplies()
    {
        var sample = new ButtonToneSelectorSample();
        var host = new Window { Content = sample };
        try
        {
            Show(host);
            foreach (Button button in sample.Children.Cast<Button>())
            {
                Assert.Equal(Kind.Default, Tone.GetTone(button));
                Assert.Null(button.Tag);
                Tone.SetTone(button, Kind.Danger);
                Flush(host);
                Assert.Equal("danger", button.Tag);
                Tone.SetTone(button, Kind.Neutral);
                Flush(host);
                Assert.Null(button.Tag);
            }
        }
        finally { host.Close(); }
    }

    internal static void AssertBlends(Control consumer, bool dark)
    {
        (int accentHover, int hover, int pressed, int hoverBorder, int pressedBorder) =
            dark ? (21, 18, 28, 55, 70) : (20, 16, 26, 45, 60);
        Color surface = ResourceColor(consumer, "NfcSurfaceBrush");
        foreach ((string tone, string targetKey, _) in _tones)
        {
            Color target = ResourceColor(consumer, targetKey);
            Color Actual(string state) => ResourceColor(consumer, $"Nvt.Button.{tone}.{state}");
            Color Blend(int targetParts)
            {
                // Average 100 integer parts using decimal arithmetic, independently of ColorMix's floating-point delta.
                byte Average(byte background, byte foreground) =>
                    (byte)decimal.Round(((100 - targetParts) * background + targetParts * foreground) / 100m);
                return Color.FromArgb(Average(surface.A, target.A), Average(surface.R, target.R),
                    Average(surface.G, target.G), Average(surface.B, target.B));
            }

            Color fill = Blend(tone == "Accent" ? accentHover : hover);
            Assert.Equal(fill, Actual("HoverFillBrush"));
            Assert.Equal(Color.FromArgb(0, fill.R, fill.G, fill.B), Actual("RestBrush"));
            Assert.Equal(Blend(pressed), Actual("PressedFillBrush"));
            Assert.Equal(Blend(hoverBorder), Actual("HoverBorderBrush"));
            Assert.Equal(Blend(pressedBorder), Actual("PressedBorderBrush"));
        }
    }
}
