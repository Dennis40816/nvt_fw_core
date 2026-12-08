// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Nvt.Core.History;

namespace Nvt.Core.Avalonia.History;

internal sealed class HistoryLines(HistoryRowLayout row, int columns) : Control
{
    internal static readonly StyledProperty<IBrush?> LineBrushProperty =
        AvaloniaProperty.Register<HistoryLines, IBrush?>(nameof(LineBrush));
    internal static readonly StyledProperty<IBrush?> SurfaceBrushProperty =
        AvaloniaProperty.Register<HistoryLines, IBrush?>(nameof(SurfaceBrush));
    internal static readonly StyledProperty<double> LaneWidthProperty =
        AvaloniaProperty.Register<HistoryLines, double>(nameof(LaneWidth));
    internal static readonly StyledProperty<double> NodeSizeProperty =
        AvaloniaProperty.Register<HistoryLines, double>(nameof(NodeSize));
    internal static readonly StyledProperty<double> LineThicknessProperty =
        AvaloniaProperty.Register<HistoryLines, double>(nameof(LineThickness));
    internal static readonly StyledProperty<double> HeaderHeightProperty =
        AvaloniaProperty.Register<HistoryLines, double>(nameof(HeaderHeight));
    internal static readonly StyledProperty<bool> IsCurrentProperty =
        AvaloniaProperty.Register<HistoryLines, bool>(nameof(IsCurrent));

    public IBrush? LineBrush { get => GetValue(LineBrushProperty); set => SetValue(LineBrushProperty, value); }
    public IBrush? SurfaceBrush { get => GetValue(SurfaceBrushProperty); set => SetValue(SurfaceBrushProperty, value); }
    public double LaneWidth { get => GetValue(LaneWidthProperty); set => SetValue(LaneWidthProperty, value); }
    public double NodeSize { get => GetValue(NodeSizeProperty); set => SetValue(NodeSizeProperty, value); }
    public double LineThickness { get => GetValue(LineThicknessProperty); set => SetValue(LineThicknessProperty, value); }
    public double HeaderHeight { get => GetValue(HeaderHeightProperty); set => SetValue(HeaderHeightProperty, value); }
    public bool IsCurrent { get => GetValue(IsCurrentProperty); set => SetValue(IsCurrentProperty, value); }

    static HistoryLines()
    {
        AffectsRender<HistoryLines>(LineBrushProperty, SurfaceBrushProperty, NodeSizeProperty, LineThicknessProperty, HeaderHeightProperty, IsCurrentProperty, LaneWidthProperty);
        AffectsMeasure<HistoryLines>(LaneWidthProperty, HeaderHeightProperty);
    }

    protected override Size MeasureOverride(Size availableSize) => new(columns * LaneWidth, HeaderHeight);

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var pen = new Pen(LineBrush, LineThickness);
        double centerY = HeaderHeight / 2;
        var center = new Point(X(row.Lane), centerY);
        foreach (int lane in row.PassingLanes) context.DrawLine(pen, new Point(X(lane), 0), new Point(X(lane), Bounds.Height));
        if (row.Up) context.DrawLine(pen, new Point(center.X, 0), center);
        if (row.Down) context.DrawLine(pen, center, new Point(center.X, Bounds.Height));
        foreach (int lane in row.JoiningLanes) context.DrawLine(pen, new Point(X(lane), 0), new Point(X(lane), centerY));
        if (row.JoiningLanes.Count > 0) DrawJoin(context, pen, centerY);
        context.DrawEllipse(IsCurrent ? LineBrush : SurfaceBrush, pen, center, NodeSize / 2, NodeSize / 2);
    }

    // Joining lanes are right of the node. One shared stroke reaches the farthest of them and leaves a gap
    // around each passing lane, so a crossing does not look like a connection.
    private void DrawJoin(DrawingContext context, Pen pen, double y)
    {
        double start = X(row.Lane);
        double end = X(row.JoiningLanes[^1]);
        double gap = LineThickness * 1.5;
        foreach (double crossing in row.PassingLanes.Select(X).Where(x => x > X(row.Lane) && x < end))
        {
            context.DrawLine(pen, new Point(start, y), new Point(crossing - gap, y));
            start = crossing + gap;
        }

        context.DrawLine(pen, new Point(start, y), new Point(end, y));
    }

    private double X(int lane) => (lane + 0.5) * LaneWidth;
}
