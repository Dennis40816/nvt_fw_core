// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.VisualTree;
using Nvt.Core.Avalonia.Tests.Choice;
using Nvt.Core.Avalonia.Theme;
using Xunit;
using static Nvt.Core.Avalonia.Tests.ListMenu.ListMenuTestHost;

namespace Nvt.Core.Avalonia.Tests.Theme;

/// <summary>
/// In the neutral Dark palette a selected item stands out more than a hovered unselected one, also without colour.
/// The test compares the relative luminance of the item's own area and of its most luminous chrome paint: fill,
/// border or ring, indicator. Text is not chrome and is not compared.
/// </summary>
[Collection(nameof(RestFillIsolation))]
public sealed class SelectionProminenceTests(ITestOutputHelper output)
{
    private const double Lead = 1.1;

    private static readonly string[] _bodies = ["RoleBorder", "ToggleBody", "TabBody", "ChoiceRow", "PART_ContentPresenter"];
    private static readonly string[] _marks = ["PrimaryPressedBorder", "ToggleCheckedOutline", "TabIndicator", "ChoiceIndicator", "ListSelectionIndicator"];
    private static readonly string[] _parents = ["NfcSurfaceBrush", "NfcSurfaceSubtleBrush"];

    private sealed record Item(string Name, Control Selected, Control Other);

    /// <summary>The accents of the three tools and a near-white one: accent, strong, surface and subtle surface.</summary>
    public static TheoryData<string, string, string, string> Accents => new()
    {
        { "#5FA5FA", "#8FBFFB", "#1A2533", "#161C26" },
        { "#53A6FF", "#86C0FF", "#192941", "#152134" },
        { "#82B11A", "#97CD1E", "#1F2A25", "#182126" },
        { "#F2EFE6", "#FFFDF6", "#2C2D31", "#1F2024" },
    };

    /// <summary>Sets the seven accent keys at application level and opts in to the neutral palette.</summary>
    internal static void UseNeutral(string accent, string strong, string surface, string subtle)
    {
        IResourceDictionary resources = Application.Current!.Resources;
        foreach ((string key, string value) in new[]
        {
            ("NfcAccentBrush", accent), ("NfcAccentStrongBrush", strong), ("NfcAccentSurfaceBrush", surface),
            ("NfcAccentSurfaceSubtleBrush", subtle), ("NfcAccentBorderBrush", accent),
            ("NfcAccentBorderStrongBrush", strong), ("NfcAccentBorderLightBrush", accent),
        })
            resources[key] = new SolidColorBrush(Color.Parse(value));
        ThemeDarkPalettes.SetDarkPalette(resources, ThemeDarkPalette.Neutral);
    }

    /// <summary>Every selectable control, with the four accents. A selected item leads at rest, hovered and pressed.</summary>
    [AvaloniaTheory]
    [MemberData(nameof(Accents))]
    public void SelectedStandsOutMoreThanHovered(string accent, string strong, string surface, string subtle)
    {
        using var scope = new AccentSelectionScope("NFC", dark: true);
        UseNeutral(accent, strong, surface, subtle);
        var panel = new WrapPanel();
        Item[] items = [.. Items(panel)];
        Window host = scope.Show(panel);
        // Lists and tabs create rows only inside the viewport.
        host.Width = 900;
        host.Height = 2400;
        Flush(host);
        Freeze(host);
        var failures = new List<string>();
        foreach (Item item in items)
        {
            SetState(item.Other, ":pointerover");
            foreach (string state in new[] { "", ":pointerover", ":pressed" })
            {
                if (state.Length > 0) SetState(item.Selected, state);
                Flush(host);
                Freeze(host);
                foreach (string parent in _parents)
                {
                    Color back = ChoiceTestHost.ResourceColor(item.Selected, parent);
                    (Color area, Color peak) selected = Read(item.Selected, back);
                    (Color area, Color peak) hovered = Read(item.Other, back);
                    var label = (ISolidColorBrush)((TemplatedControl)item.Selected).Foreground!;
                    double text = ShownColor.Contrast(ShownColor.Over(label, selected.area), selected.area);
                    if (text < 4.5) failures.Add($"{accent} | {item.Name} | selected{state} | {parent} | label {text:F2}");
                    foreach ((string what, Color first, Color second) in new[]
                    {
                        ("area", selected.area, hovered.area), ("peak", selected.peak, hovered.peak),
                    })
                    {
                        double lead = ShownColor.Contrast(first, second) * (Luminance(first) < Luminance(second) ? -1 : 1);
                        string line = $"{accent} | {item.Name} | selected{state} | {parent} | {what} | selected {first} " +
                            $"{ShownColor.Contrast(first, back):F2} | hovered {second} {ShownColor.Contrast(second, back):F2} | lead {lead:F2}";
                        output.WriteLine(line);
                        if (lead < Lead) failures.Add(line);
                    }
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    // The state table of the neutral palette. Selected states name their exact fill: tabs and segments keep one grey,
    // toggles that a second click turns off lighten on hover and press. Unselected states are checked by the ladder.
    private static readonly (string State, bool Selected, string Pseudo, string? Tab, string? Toggle)[] _states =
    [
        ("rest", false, "", null, null),
        ("hover", false, ":pointerover", null, null),
        ("pressed", false, ":pointerover :pressed", null, null),
        ("focus", false, ":focus-visible", null, null),
        ("disabled", false, ":disabled", null, null),
        ("selected", true, "", "#45464A", "#45464A"),
        ("selected hover", true, ":pointerover", "#45464A", "#505156"),
        ("selected pressed", true, ":pointerover :pressed", "#45464A", "#5A5B60"),
        ("selected focus", true, ":focus-visible", "#45464A", "#45464A"),
        ("selected disabled", true, ":disabled", null, null),
    ];

    // Name, classes (null for a TabItem), and whether a selected one behaves like a tab.
    private static readonly (string Name, string? Classes, bool Tab)[] _kinds =
    [
        ("tab", null, true), ("marked tab", null, true), ("toggle tab", "toggleTab", true), ("segment", "toggleSegment", true),
        ("ghost toggle", "actionGhost", false), ("ghost icon toggle", "actionGhost actionIconButton", false),
        ("chip toggle", "chipAction", false), ("neutral toggle", "actionNeutral", false),
        ("toggle icon", "toggleIcon", false), ("soft toggle", "toggleSoft", false),
    ];

    private static readonly string[] _surfaces = ["NfcSurfaceBrush", "NfcSurfaceSubtleBrush", "NfcAppBackgroundBrush"];

    /// <summary>
    /// On every surface, rest, hover and selected rise in luminance by at least 1.25:1 per step. Every state keeps a readable
    /// label. The focus ring keeps 3:1 against the surface and the selected fill, and the tab indicator against its fill.
    /// </summary>
    [AvaloniaTheory]
    [MemberData(nameof(Accents))]
    public void NeutralStateLadderHoldsForTabsTogglesAndSegments(string accent, string strong, string surface, string subtle)
    {
        using var scope = new AccentSelectionScope("NFC", dark: true);
        UseNeutral(accent, strong, surface, subtle);
        var panel = new WrapPanel();
        var controls = new Dictionary<(string Kind, string State), TemplatedControl>();
        foreach (var kind in _kinds)
            foreach (var state in _states)
                controls[(kind.Name, state.State)] = Make(panel, kind.Name, kind.Classes, state.Selected);
        Window host = scope.Show(panel);
        host.Width = 900;
        host.Height = 2400;
        Flush(host);
        Freeze(host);
        foreach (var kind in _kinds)
        {
            foreach (var state in _states)
            {
                TemplatedControl control = controls[(kind.Name, state.State)];
                if (state.Pseudo == ":disabled") control.IsEnabled = false;
                else foreach (string pseudo in state.Pseudo.Split(' ', StringSplitOptions.RemoveEmptyEntries)) SetState(control, pseudo);
            }
        }

        Flush(host);
        Freeze(host);
        Color track = ChoiceTestHost.ResourceColor(host, "Nvt.Controls.SegmentTrackBrush");
        var failures = new List<string>();
        foreach (var kind in _kinds)
        {
            foreach ((string name, Color parent) in Surfaces(host))
            {
                Color under = kind.Name == "segment" ? track : parent;
                var fills = new Dictionary<string, Color>();
                foreach (var state in _states)
                {
                    TemplatedControl control = controls[(kind.Name, state.State)];
                    Border[] parts = [.. control.GetVisualDescendants().OfType<Border>()];
                    Border body = parts.First(part => _bodies.Contains(part.Name));
                    Color fill = fills[state.State] = body.Background is { } paint ? ShownColor.Over(paint, under) : under;
                    string where = $"{accent} | {kind.Name} | {state.State} | {name} | {fill}";
                    var label = (ISolidColorBrush)control.Foreground!;
                    double text = ShownColor.Contrast(ShownColor.Over(label, fill), fill);
                    double floor = state.Pseudo == ":disabled" ? 3 : 4.5;
                    output.WriteLine($"{where} | label {text:F2} | surface {ShownColor.Contrast(fill, parent):F2}");
                    if (text < floor) failures.Add($"{where} | label {text:F2} < {floor}");
                    string? exact = kind.Tab ? state.Tab : state.Toggle;
                    if (exact is not null && fill != Color.Parse(exact)) failures.Add($"{where} | expected {exact}");
                    foreach (Border ring in parts.Where(part => part.Name is "TabFocusRing" or "ToggleFocusRing" && part.IsVisible))
                    {
                        Color edge = ShownColor.Over(ring.BorderBrush!, under);
                        double around = ShownColor.Contrast(edge, under);
                        output.WriteLine($"{where} | ring {around:F2} | on fill {ShownColor.Contrast(edge, fill):F2}");
                        if (around < 3 || (state.Selected && ShownColor.Contrast(edge, fill) < 3)) failures.Add($"{where} | ring {around:F2}");
                    }

                    foreach (Border mark in parts.Where(part => part.Name == "TabIndicator" && part.IsVisible))
                    {
                        double seen = ShownColor.Contrast(ShownColor.Over(mark.Background!, fill), fill);
                        output.WriteLine($"{where} | indicator {seen:F2}");
                        if (seen < 3) failures.Add($"{where} | indicator {seen:F2}");
                    }
                }

                foreach ((string lower, string upper) in new[] { ("rest", "hover"), ("hover", "selected") })
                {
                    double step = ShownColor.Contrast(fills[upper], fills[lower]);
                    string line = $"{accent} | {kind.Name} | {name} | {lower} {fills[lower]} < {upper} {fills[upper]} | {step:F3}";
                    output.WriteLine(line);
                    if (step < 1.25 || Luminance(fills[upper]) <= Luminance(fills[lower])) failures.Add(line);
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join(Environment.NewLine, failures));
    }

    /// <summary>
    /// Selected greys keep their text readable: a console count and its pressed Trace icon, an active chip that is not
    /// checked, and a danger-tone ghost toggle, which takes the near-white label.
    /// </summary>
    [AvaloniaFact]
    public void SelectedGreysKeepConsoleChipAndDangerContentReadable()
    {
        using var scope = new AccentSelectionScope("NFC", dark: true);
        UseNeutral("#5FA5FA", "#8FBFFB", "#1A2533", "#161C26");
        var uri = new Uri("avares://Nvt.Core.Avalonia/LogConsole/ConsoleControlStyles.axaml");
        Application.Current!.Styles.Add(new StyleInclude(uri) { Source = uri });
        var icon = new TextBlock { Classes = { "nvtIcon" }, Text = "x" };
        var count = new TextBlock { Classes = { "consoleLevelCount" }, Text = "3" };
        var level = new ToggleButton
        {
            Classes = { "toggleSoft", "consoleToggle", "consoleLevelItem", "consoleTrace" },
            IsChecked = true,
            Content = new StackPanel { Children = { icon, count } },
        };
        var chip = new ToggleButton { Classes = { "actionGhost", "chipAction", "active" }, Content = "Chip" };
        var danger = new ToggleButton { Classes = { "actionGhost" }, Content = "Danger", IsChecked = true };
        ButtonTone.SetTone(danger, ButtonToneKind.Danger);
        Window host = scope.Show(new StackPanel { Children = { level, chip, danger } });
        SetState(level, ":pointerover");
        SetState(level, ":pressed");
        SetState(chip, ":pointerover");
        Flush(host);
        Freeze(host);
        Assert.Equal(ChoiceTestHost.ResourceColor(level, "NfcTextBrush"), ChoiceTestHost.ColorOf(count.Foreground));
        Color fill = ChoiceTestHost.ColorOf(level.GetVisualDescendants().OfType<Border>().First(part => _bodies.Contains(part.Name)).Background);
        Assert.Equal(ChoiceTestHost.ResourceColor(level, "Nvt.Controls.ToggledPressedFillBrush"), fill);
        Assert.True(ShownColor.Contrast(ChoiceTestHost.ColorOf(icon.Foreground), fill) >= 3);
        Assert.Equal(ChoiceTestHost.ResourceColor(chip, "Nvt.Controls.ToggledPointerOverFillBrush"), ChoiceTestHost.ColorOf(chip.Background));
        Assert.Equal(ChoiceTestHost.ResourceColor(danger, "NfcTextStrongBrush"), ChoiceTestHost.ColorOf(danger.Foreground));
    }

    // #0A0A0A is an application canvas, darker than any Core surface.
    private static IEnumerable<(string Name, Color Color)> Surfaces(Window host) =>
        _surfaces.Select(key => (key, ChoiceTestHost.ResourceColor(host, key))).Append(("canvas", Color.Parse("#0A0A0A")));

    private static TemplatedControl Make(Panel panel, string name, string? classes, bool selected)
    {
        if (classes is null)
        {
            var target = new TabItem { Header = "Tab" };
            var other = new TabItem { Header = "Tab" };
            var tabs = new TabControl { ItemsSource = new[] { other, target } };
            if (name == "marked tab") tabs.Classes.Add("marked");
            panel.Children.Add(tabs);
            tabs.SelectedIndex = selected ? 1 : 0;
            return target;
        }

        var button = new ToggleButton { Content = "On", IsChecked = selected };
        foreach (string part in classes.Split(' ')) button.Classes.Add(part);
        panel.Children.Add(button);
        return button;
    }

    private static IEnumerable<Item> Items(Panel panel) => Buttons(panel).Concat(Containers(panel));

    private static Item Toggle(Panel panel, string name, string classes, ButtonToneKind tone = ButtonToneKind.Default)
    {
        ToggleButton Make(bool selected)
        {
            var button = new ToggleButton { Content = name, IsChecked = selected };
            foreach (string part in classes.Split(' ')) button.Classes.Add(part);
            ButtonTone.SetTone(button, tone);
            panel.Children.Add(button);
            return button;
        }

        return new Item(name, Make(true), Make(false));
    }

    private static Item Active(Panel panel, string name, string classes)
    {
        Button Make(bool selected)
        {
            var button = new Button { Content = name };
            foreach (string part in classes.Split(' ')) button.Classes.Add(part);
            if (selected) button.Classes.Add("active");
            panel.Children.Add(button);
            return button;
        }

        return new Item(name, Make(true), Make(false));
    }

    private static IEnumerable<Item> Buttons(Panel panel)
    {
        yield return Toggle(panel, "ghost tab", "actionGhost");
        yield return Toggle(panel, "ghost tab, Accent tone", "actionGhost", ButtonToneKind.Accent);
        yield return Toggle(panel, "ghost tab, Danger tone", "actionGhost", ButtonToneKind.Danger);
        yield return Toggle(panel, "ghost tab, Neutral tone", "actionGhost", ButtonToneKind.Neutral);
        yield return Toggle(panel, "chip toggle, Neutral tone", "chipAction", ButtonToneKind.Neutral);
        yield return Toggle(panel, "neutral toggle, Neutral tone", "actionNeutral", ButtonToneKind.Neutral);
        yield return Toggle(panel, "ghost icon toggle", "actionGhost actionIconButton");
        yield return Toggle(panel, "flat ghost", "actionGhost flat");
        yield return Toggle(panel, "rail item", "actionGhost flat rail");
        yield return Toggle(panel, "marked rail item", "actionGhost flat rail marked");
        yield return Active(panel, "flat ghost active", "actionGhost flat");
        yield return Toggle(panel, "chip toggle", "chipAction");
        yield return Active(panel, "chip active", "chipAction");
        yield return Toggle(panel, "neutral toggle", "actionNeutral");
        yield return Toggle(panel, "neutral floating toggle", "actionNeutral floating");
        yield return Toggle(panel, "icon toggle role", "actionIconButton");
        yield return Toggle(panel, "primary toggle", "actionPrimary");
        yield return Toggle(panel, "danger toggle", "actionDanger");
        yield return Toggle(panel, "toggle tab", "toggleTab");
        yield return Toggle(panel, "segment", "toggleSegment");
        yield return Toggle(panel, "danger segment", "toggleSegment danger");
        yield return Toggle(panel, "toggle icon", "toggleIcon");
        yield return Toggle(panel, "soft toggle", "toggleSoft");
    }

    // Tabs, list rows, combo rows, check boxes and radio buttons.
    private static IEnumerable<Item> Containers(Panel panel)
    {
        foreach (bool marked in new[] { false, true })
        {
            var first = new TabItem { Header = "Tab" };
            var second = new TabItem { Header = "Tab" };
            var tabs = new TabControl { ItemsSource = new[] { first, second } };
            if (marked) tabs.Classes.Add("marked");
            panel.Children.Add(tabs);
            yield return new Item(marked ? "marked tab" : "tab", first, second);

            var row = new ListBoxItem { Content = "Row" };
            var next = new ListBoxItem { Content = "Row" };
            var list = new ListBox { ItemsSource = new[] { row, next } };
            if (marked) list.Classes.Add("marked");
            panel.Children.Add(list);
            list.SelectedIndex = 0;
            yield return new Item(marked ? "marked list row" : "list row", row, next);

            var choice = new ComboBoxItem { Content = "Row", IsSelected = true };
            var other = new ComboBoxItem { Content = "Row" };
            if (marked)
            {
                choice.Classes.Add("marked");
                other.Classes.Add("marked");
            }

            panel.Children.Add(choice);
            panel.Children.Add(other);
            yield return new Item(marked ? "marked combo row" : "combo row", choice, other);
        }

        foreach (bool radio in new[] { false, true })
        {
            ToggleButton Make(bool selected)
            {
                ToggleButton button = radio ? new RadioButton { GroupName = selected ? "a" : "b" } : new CheckBox();
                button.Content = "Choice";
                button.IsChecked = selected;
                panel.Children.Add(button);
                return button;
            }

            yield return new Item(radio ? "radio row" : "check row", Make(true), Make(false));
        }
    }

    private static void SetState(Control control, string state) => ((IPseudoClasses)control.Classes).Set(state, true);

    // The area is the item's own body. The peak is the most luminous paint of the body and its marks.
    private static (Color Area, Color Peak) Read(Control control, Color back)
    {
        Color area = back;
        var paints = new List<Color>();
        foreach (Visual visual in control.GetVisualDescendants().Where(part => part.IsEffectivelyVisible))
        {
            if (visual is ContentPresenter { Name: "PART_ContentPresenter", Background: { } shown } && control is ListBoxItem)
                paints.Add(area = ShownColor.Over(shown, back));
            if (visual is not Border border) continue;
            bool body = _bodies.Contains(border.Name);
            if (!body && !_marks.Contains(border.Name)) continue;
            Color fill = border.Background is { } background ? ShownColor.Over(background, back) : back;
            paints.Add(fill);
            if (body) area = fill;
            if (border.BorderBrush is { } edge && border.BorderThickness != default) paints.Add(ShownColor.Over(edge, fill));
        }

        Assert.NotEmpty(paints);
        return (area, paints.MaxBy(Luminance));
    }

    private static double Luminance(Color color) => ShownColor.Contrast(color, Colors.Black);
}
