// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Avalonia.VisualTree;
using Nvt.Core.Avalonia.History;
using Nvt.Core.Avalonia.Tests.ListMenu;
using Nvt.Core.History;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.History;

public sealed class HistoryTreeViewTests
{
    [AvaloniaFact]
    public void RowsRenderInNewestFirstOrderWithFlatExpanders()
    {
        var tree = CreateTree();
        Window host = Show(tree);
        try
        {
            Assert.Equal(["Newest", "Other", "Root"], Expanders(tree)
                .Select(AutomationProperties.GetName));
            Assert.All(Expanders(tree), row => Assert.Contains("flat", row.Classes));
            Assert.Empty(tree.GetVisualDescendants().OfType<ScrollViewer>());
        }
        finally { host.Close(); }
    }

    [AvaloniaFact]
    public void PointerOpensAndClosesDetailsIndependently()
    {
        var tree = CreateTree();
        Window host = Show(tree);
        try
        {
            Expander[] rows = Expanders(tree);
            ToggleButton header = Header(rows[0]);
            Point point = header.TranslatePoint(new Point(header.Bounds.Width / 2, header.Bounds.Height / 2), host)!.Value;

            host.MouseDown(point, MouseButton.Left);
            host.MouseUp(point, MouseButton.Left);
            host.UpdateLayout();

            Assert.True(rows[0].IsExpanded);
            Assert.False(rows[1].IsExpanded);
            Assert.True(Details(rows[0]).IsEffectivelyVisible);
            Assert.Equal("Details A", Details(rows[0]).Text);
            rows[1].IsExpanded = true;
            host.UpdateLayout();
            Assert.True(rows[0].IsExpanded);
            host.MouseDown(point, MouseButton.Left);
            host.MouseUp(point, MouseButton.Left);
            host.UpdateLayout();
            Assert.False(rows[0].IsExpanded);
            Assert.True(rows[1].IsExpanded);
            Assert.False(Details(rows[0]).IsEffectivelyVisible);
        }
        finally { host.Close(); }
    }

    [AvaloniaFact]
    public void KeyboardFocusRingStaysInsideTheHeader()
    {
        var tree = CreateTree();
        Window host = Show(tree);
        try
        {
            ToggleButton header = Header(Expanders(tree)[0]);
            Assert.True(header.Focus(NavigationMethod.Tab));
            host.UpdateLayout();

            Border ring = Assert.Single(header.GetVisualDescendants().OfType<Border>(), control => control.Name == "ExpanderFocusRing");
            Assert.True(ring.IsVisible);
            Assert.Equal(new Rect(header.Bounds.Size).Deflate(ring.Margin), ring.Bounds);
            Assert.True(ring.Margin.Left > 0 && ring.Margin.Top > 0 && ring.Margin.Right > 0 && ring.Margin.Bottom > 0);
        }
        finally { host.Close(); }
    }

    [AvaloniaFact]
    public void AJoiningLineLeavesAGapWhereItCrossesAnotherBranch()
    {
        var tree = new HistoryTreeView
        {
            Entries =
            [
                new("a", "inner", "A", "", null), new("b", "root", "B", "", null), new("c", "inner", "C", "", null),
                new("inner", "root", "Inner", "", null), new("root", null, "Root", "", null),
            ],
        };
        Window host = Show(tree);
        try
        {
            HistoryLines[] lines = Lines(tree);
            double lane = lines[0].LaneWidth;
            double crossing = lane * 1.5;
            double gap = lines[0].LineThickness * 1.5;
            Rect[] painted = Paint(lines[3]).Select(drawing => drawing.Geometry!.Bounds).ToArray();
            Rect[] flat = painted.Where(bounds => bounds.Height == 0).ToArray();
            Rect joining = Assert.Single(painted, bounds => bounds.Width == 0 && bounds.X == lane * 2.5);

            Assert.Equal([lane * 0.5, crossing + gap], flat.Select(bounds => bounds.Left));
            Assert.Equal([crossing - gap, lane * 2.5], flat.Select(bounds => bounds.Right));
            Assert.Equal(0, joining.Top);
            Assert.Equal(flat[1].Top, joining.Bottom);
            Assert.Contains(painted, bounds => bounds.Width == 0 && bounds.X == crossing &&
                bounds.Top == 0 && bounds.Bottom == lines[3].Bounds.Height);
            Assert.Contains(Paint(lines[2]).Select(drawing => drawing.Geometry!.Bounds),
                bounds => bounds.Width == 0 && bounds.X == joining.X && bounds.Bottom == lines[2].Bounds.Height);
        }
        finally { host.Close(); }
    }

    [AvaloniaFact]
    public void SeveralJoiningLinesShareOneStroke()
    {
        var tree = new HistoryTreeView
        {
            Entries =
            [
                new("a", "root", "A", "", null), new("b", "root", "B", "", null), new("c", "root", "C", "", null),
                new("root", null, "Root", "", null),
            ],
        };
        Window host = Show(tree);
        try
        {
            HistoryLines line = Lines(tree)[3];
            Rect flat = Assert.Single(Paint(line).Select(drawing => drawing.Geometry!.Bounds), bounds => bounds.Height == 0);

            Assert.Equal(line.LaneWidth * 0.5, flat.Left);
            Assert.Equal(line.LaneWidth * 2.5, flat.Right);
        }
        finally { host.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Space)]
    public void FocusedHeaderTogglesDetailsWithKeyboard(Key key)
    {
        var tree = CreateTree();
        Window host = Show(tree);
        try
        {
            Expander row = Expanders(tree)[0];
            Assert.True(Header(row).Focus());

            host.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            host.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            host.UpdateLayout();

            Assert.True(row.IsExpanded);
            Assert.True(Details(row).IsEffectivelyVisible);
            host.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            host.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            host.UpdateLayout();
            Assert.False(row.IsExpanded);
            Assert.False(Details(row).IsEffectivelyVisible);
        }
        finally { host.Close(); }
    }

    [AvaloniaFact]
    public void CurrentNodeUsesAFilledShapeAndHostAccessibleWord()
    {
        var tree = CreateTree();
        tree.CurrentId = "a";
        tree.CurrentLabel = "Active revision";
        Window host = Show(tree);
        try
        {
            HistoryLines[] lines = Lines(tree);
            GeometryDrawing filled = Paint(lines[0])[^1];
            GeometryDrawing hollow = Paint(lines[1])[^1];

            Assert.Equal(lines[0].LineBrush, filled.Brush);
            Assert.Equal(lines[1].SurfaceBrush, hollow.Brush);
            Assert.NotEqual(filled.Brush, hollow.Brush);
            Assert.NotNull(hollow.Pen);
            Assert.Equal("Newest Active revision", AutomationProperties.GetName(Header(Expanders(tree)[0])));
            Assert.Equal("Other", AutomationProperties.GetName(Header(Expanders(tree)[1])));
        }
        finally { host.Close(); }
    }

    [AvaloniaFact]
    public void LinesReachBothEdgesAcrossAnOpenedRow()
    {
        var tree = CreateTree();
        Window host = Show(tree);
        try
        {
            HistoryLines[] lines = Lines(tree);
            double collapsedHeight = lines[1].Bounds.Height;
            Expanders(tree)[1].IsExpanded = true;
            host.UpdateLayout();
            GeometryDrawing[] painted = Paint(lines[1]);
            Rect passing = painted[0].Geometry!.Bounds;
            Rect outgoing = painted[1].Geometry!.Bounds;

            Assert.True(lines[1].Bounds.Height > collapsedHeight);
            Assert.Equal(0, passing.Top);
            Assert.Equal(lines[1].Bounds.Height, passing.Bottom);
            Assert.Equal(lines[1].Bounds.Height, outgoing.Bottom);
            double bottom = lines[1].TranslatePoint(new Point(0, lines[1].Bounds.Height), tree)!.Value.Y;
            Assert.Equal(bottom, lines[2].TranslatePoint(default, tree)!.Value.Y);
        }
        finally { host.Close(); }
    }

    [AvaloniaFact]
    public void ReplacingEntriesRebuildsRowsAndLayout()
    {
        var tree = CreateTree();
        Window host = Show(tree);
        try
        {
            Expanders(tree)[0].IsExpanded = true;
            tree.Entries = [new("a", "cut", "Replacement", "New meta", "New details")];
            host.UpdateLayout();

            Expander row = Assert.Single(Expanders(tree));
            Assert.Equal("Replacement", AutomationProperties.GetName(row));
            Assert.False(row.IsExpanded);
            HistoryLines line = Assert.Single(Lines(tree));
            Assert.Equal(line.LaneWidth, line.Bounds.Width);
            Assert.Equal(line.Bounds.Height, Paint(line)[0].Geometry!.Bounds.Bottom);
        }
        finally { host.Close(); }
    }

    [AvaloniaFact]
    public void HeadersShowTheTimeAndTitleOfTheCurrentEntries()
    {
        var tree = CreateTree();
        Window host = Show(tree);
        try
        {
            Assert.Equal(["Time A Newest", "Time B Other", "Time C Root"], Expanders(tree).Select(VisibleHeaderText));

            tree.Entries = [new("a", "cut", "Replacement", "New meta", "New details")];
            host.UpdateLayout();

            Assert.Equal("New meta Replacement", VisibleHeaderText(Assert.Single(Expanders(tree))));
        }
        finally { host.Close(); }
    }

    [AvaloniaFact]
    public void EntriesOwnASnapshotAndIgnoreInPlaceMutation()
    {
        HistoryEntry[] entries = [new("a", null, "Original", "", null)];
        var tree = new HistoryTreeView { Entries = entries };
        entries[0] = new("b", null, "Changed", "", null);
        Window host = Show(tree);
        try
        {
            Assert.Equal("a", tree.Entries[0].Id);
            Assert.Equal("Original", AutomationProperties.GetName(Assert.Single(Expanders(tree))));
            Assert.Throws<NotSupportedException>(() => ((IList<HistoryEntry>)tree.Entries).Clear());
        }
        finally { host.Close(); }
    }

    [AvaloniaFact]
    public void InvalidReplacementLeavesThePublishedRowsIntact()
    {
        var tree = CreateTree();
        Window host = Show(tree);
        try
        {
            IReadOnlyList<HistoryEntry> snapshot = tree.Entries;
            Expander firstRow = Expanders(tree)[0];

            Assert.Throws<ArgumentException>(() => tree.Entries = [new("invalid", "invalid", "Invalid", "", null)]);

            Assert.Same(snapshot, tree.Entries);
            Assert.Same(firstRow, Expanders(tree)[0]);
            Assert.Equal(3, Expanders(tree).Length);
        }
        finally { host.Close(); }
    }

    [AvaloniaFact]
    public void UpdatingCurrentAndTemplatePreservesExpansion()
    {
        var tree = CreateTree();
        Window host = Show(tree);
        try
        {
            Expander row = Expanders(tree)[0];
            row.IsExpanded = true;
            tree.CurrentId = "b";
            tree.CurrentLabel = "Current";
            tree.DetailsTemplate = new FuncDataTemplate<object>((value, _) => new TextBlock { Text = $"Updated {value}", Classes = { "historyDetails" } });
            host.UpdateLayout();

            Assert.True(row.IsExpanded);
            Assert.Equal("Updated Details A", Details(row).Text);
            Assert.Equal("Other Current", AutomationProperties.GetName(Expanders(tree)[1]));
            Assert.Equal(Lines(tree)[1].LineBrush, Paint(Lines(tree)[1])[^1].Brush);
            Assert.Equal(Lines(tree)[0].SurfaceBrush, Paint(Lines(tree)[0])[^1].Brush);
        }
        finally { host.Close(); }
    }

    private static HistoryTreeView CreateTree() => new()
    {
        Entries =
        [
            new("a", "root", "Newest", "Time A", "Details A"),
            new("b", "root", "Other", "Time B", "Details B"),
            new("root", null, "Root", "Time C", "Details C"),
        ],
        DetailsTemplate = new FuncDataTemplate<object>((value, _) => new TextBlock
        {
            Text = value?.ToString(),
            Height = 96,
            Classes = { "historyDetails" },
        }),
    };

    private static Window Show(HistoryTreeView tree)
    {
        Window host = ListMenuTestHost.Create(new ScrollViewer { Content = tree });
        ListMenuTestHost.Include(host, "ExpanderStyles");
        var uri = new Uri("avares://Nvt.Core.Avalonia/History/HistoryStyles.axaml");
        host.Styles.Add(new StyleInclude(uri) { Source = uri });
        ListMenuTestHost.Show(host);
        return host;
    }

    private static string VisibleHeaderText(Expander row) => string.Join(' ', Header(row).GetVisualDescendants().OfType<TextBlock>()
        .Where(text => text.IsEffectivelyVisible && text.Bounds.Width > 0).Select(text => text.Text));

    private static Expander[] Expanders(HistoryTreeView tree) => tree.GetVisualDescendants().OfType<Expander>().ToArray();
    private static HistoryLines[] Lines(HistoryTreeView tree) => tree.GetVisualDescendants().OfType<HistoryLines>().ToArray();
    private static ToggleButton Header(Expander row) => Assert.Single(row.GetVisualDescendants().OfType<ToggleButton>(), control => control.Name == "ExpanderHeader");
    private static TextBlock Details(Expander row) => Assert.Single(row.GetVisualDescendants().OfType<TextBlock>(), control => control.Classes.Contains("historyDetails"));
    private static GeometryDrawing[] Paint(HistoryLines lines)
    {
        var drawing = new DrawingGroup();
        using (DrawingContext context = drawing.Open()) lines.Render(context);
        return Flatten(drawing).OfType<GeometryDrawing>().ToArray();
    }
    private static IEnumerable<Drawing> Flatten(Drawing drawing) => drawing is DrawingGroup group
        ? group.Children.SelectMany(Flatten) : [drawing];
}
