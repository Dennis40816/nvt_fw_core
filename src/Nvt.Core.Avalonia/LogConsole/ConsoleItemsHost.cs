// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections;
using System.Collections.Immutable;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Nvt.Core.Avalonia.Theme;
using Nvt.Core.LogConsole;

namespace Nvt.Core.Avalonia.LogConsole;

// Pixel-scrolling recycling items host. Projection rows are borrowed, never cloned or owned.
internal sealed class ConsoleItemsHost : Panel, ILogicalScrollable
{
    // UI thread only. This source identity survives every projection and every scroll.
    internal sealed class RowSource : IReadOnlyList<ConsoleRow>
    {
        internal ConsoleProjection? Projection { get; set; }
        public int Count => Projection?.Rows.Length ?? 0;
        public ConsoleRow this[int index] => Projection!.Rows[index];
        public IEnumerator<ConsoleRow> GetEnumerator() { for (var i = 0; i < Count; i++) yield return this[i]; }
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    // All host state, including the source, caches, pool and scroll geometry, is UI-thread only.
    private ConsoleListView? _view;
    private readonly Dictionary<ConsoleRowId, ConsoleRowPresenter> _realized = [];
    private readonly Stack<ConsoleRowPresenter> _pool = [];
    private readonly Dictionary<ConsoleRowId, HeightMeasurement> _heights = [];
    private double[] _tops = [0];
    private double _insetScale = 1;
    private Size _viewport;
    private Vector _offset;
    private int _measureDepth;
    private int _measurePasses;
    private ImmutableArray<ConsoleRowId> _rowOrder;
    private Configuration? _configuration;
    // UI thread only; realization changes are delivered once at the completed layout pass.
    private bool _realizationChanged;
    internal int MeasurePasses => _measurePasses;
    private long _rowVisits;
    internal long RowVisits => _rowVisits;
    // A user position under the current height index, retained only through the outer measure pass.
    private (int Index, double Inset)? _measureReadingPosition;
    internal bool IsMeasuring => _measureDepth != 0;
    internal void PreserveUserScrollDuringMeasure()
    {
        if (IsMeasuring) _measureReadingPosition = CaptureReadingPosition();
    }
    internal void ClearUserScrollDuringMeasure() => _measureReadingPosition = null;
    internal IReadOnlyDictionary<ConsoleRowId, HeightMeasurement> MeasuredHeights => _heights;
    internal RowSource ItemsSource { get; } = new();

    public ConsoleItemsHost()
    {
        ClipToBounds = true;
        LayoutUpdated += RealizationLaidOut;
    }

    internal void NoteChildSetChanged() => _realizationChanged = true;

    private void RealizationLaidOut(object? sender, EventArgs e)
    {
        if (!_realizationChanged) return;
        _realizationChanged = false;
        if (_view is { } view && ControlAutomationPeer.FromElement(view) is ConsoleListAutomationPeer peer)
            peer.InvalidateRealizedChildren();
    }
    public bool CanHorizontallyScroll { get; set; }
    public bool CanVerticallyScroll { get; set; }
    public bool IsLogicalScrollEnabled => true;
    private double RowHeight => UiResourceResolver.GetDouble(this, "Nvt.Console.List.RowHeight");
    private bool PreservesReadingPosition => _view?.ViewState.Follow is ConsoleFollow.Paused
        || _view?.UserScrollPending == true;
    public Size ScrollSize => new(0, RowHeight);
    public Size PageScrollSize => new(0, Math.Max(RowHeight, Viewport.Height - RowHeight));
    public Size Extent => new(Viewport.Width, _tops[^1]);
    public Size Viewport => _viewport;
    public Vector Offset
    {
        get => _offset;
        set
        {
            VerifyAccess();
            var next = new Vector(0, Math.Clamp(value.Y, 0, Math.Max(0, Extent.Height - Viewport.Height)));
            if (next == _offset) return;
            _offset = next;
            InvalidateMeasure();
            RaiseScrollInvalidated(EventArgs.Empty);
        }
    }
    public event EventHandler? ScrollInvalidated;
    public void RaiseScrollInvalidated(EventArgs e) => ScrollInvalidated?.Invoke(this, e);
    private void NotifyGeometryChanged()
    {
        // The scroll viewer may clamp Offset while handling geometry. Those are the list's writes.
        if (_view is { } view) view.ScrollProgrammatically(() => RaiseScrollInvalidated(EventArgs.Empty));
        else RaiseScrollInvalidated(EventArgs.Empty);
    }
    public bool BringIntoView(Control target, Rect targetRect) => false;
    public Control? GetControlInDirection(NavigationDirection direction, Control? from) => null;
    internal bool AtEnd => Extent.Height - Viewport.Height - Offset.Y <= 1;
    internal void ScrollToEnd() => SetScrollOffset(new(0, Math.Max(0, Extent.Height - Viewport.Height)));
    private void SetScrollOffset(Vector offset)
    {
        if (_view is { } view) view.ScrollProgrammatically(() => Offset = offset);
        else Offset = offset;
    }

    internal void Synchronize(ConsoleListView view)
    {
        VerifyAccess();
        _view = view;
        var configuration = new Configuration(view.Projection, view.ViewState.ExpandedIds, view.TimeOptions, view.TimeMode, view.Controller);
        if (_configuration == configuration)
        {
            foreach (var container in _realized.Values) container.RefreshInteraction();
            return;
        }
        _configuration = configuration;
        if (!ReferenceEquals(ItemsSource.Projection, view.Projection))
        {
            _rowOrder = default;
            _realizationChanged = true;
        }
        ItemsSource.Projection = view.Projection;
        var retained = ItemsSource.Select(row => row.Id).ToHashSet();
        foreach (var id in _heights.Keys.Where(id => !retained.Contains(id)).ToArray()) _heights.Remove(id);
        foreach (var id in _realized.Keys.Where(id => !retained.Contains(id)).ToArray()) Recycle(id);
        // Rebind borrowed content before returning: the caller may immediately dispose the old leases.
        for (var index = 0; index < ItemsSource.Count; index++)
        {
            var row = ItemsSource[index];
            _rowVisits++;
            if (_realized.TryGetValue(row.Id, out var container)) container.Configure(row, view, index);
        }
        RebuildHeights();
        InvalidateMeasure();
        NotifyGeometryChanged();
    }

    private double MessageWidth => ConsoleRowPresenter.GetMessageWidth(this, Viewport.Width,
        _view?.TimeMode != ConsoleTimeMode.Hidden);

    private void RebuildHeights()
    {
        _tops = new double[ItemsSource.Count + 1];
        var rowHeight = RowHeight;
        var messageWidth = MessageWidth;
        for (var i = 0; i < ItemsSource.Count; i++)
        {
            _rowVisits++;
            var row = ItemsSource[i];
            var height = rowHeight;
            if (_view!.ViewState.ExpandedIds.Contains(row.Id))
                height = _heights.TryGetValue(row.Id, out var measured) && measured.Version == row.TextVersion
                    && measured.Width == messageWidth ? measured.Height
                    : ConsoleTextPresenter.Estimate(row.TextContent.Length, messageWidth, this);
            _tops[i + 1] = _tops[i] + height;
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        VerifyAccess();
        _measurePasses++;
        _measureDepth++;
        try { return MeasureViewport(availableSize); }
        finally
        {
            if (--_measureDepth == 0) _measureReadingPosition = null;
        }
    }

    private Size MeasureViewport(Size availableSize)
    {
        VerifyAccess();
        var width = double.IsFinite(availableSize.Width) ? availableSize.Width : Bounds.Width;
        var height = double.IsFinite(availableSize.Height) ? availableSize.Height : Bounds.Height;
        var viewport = new Size(Math.Max(0, width), Math.Max(0, height));
        var wasAtEnd = AtEnd;
        var readingPosition = CaptureReadingPosition();
        var widthChanged = _viewport.Width != viewport.Width;
        var reading = widthChanged && PreservesReadingPosition
            ? _view?.PendingReadingAnchor ?? CaptureAnchor() : null;
        var viewportChanged = _viewport != viewport;
        _viewport = viewport;
        if (widthChanged)
        {
            _heights.Clear();
            RebuildHeights();
            if (reading is not null)
            {
                RestoreAnchor(reading, ItemsSource.Projection?.ResolvedAnchorId);
                readingPosition = CaptureReadingPosition();
            }
        }
        if (viewportChanged) NotifyGeometryChanged();
        if (_view is null || ItemsSource.Count == 0 || height <= 0) { ClearRealized(); return viewport; }
        for (var pass = 0; pass < 3; pass++)
        {
            if (!MeasureVisibleRows(width, height)) break;
            readingPosition = _measureReadingPosition ?? readingPosition;
            RebuildHeights();
            if (_measureReadingPosition is not null || PreservesReadingPosition)
                RestoreReadingPosition(readingPosition);
            else if (wasAtEnd) ScrollToEnd();
            NotifyGeometryChanged();
        }
        if (_measureReadingPosition is null)
        {
            if (reading is not null) RestoreAnchor(reading, ItemsSource.Projection?.ResolvedAnchorId);
            else if (wasAtEnd && !PreservesReadingPosition) ScrollToEnd();
        }
        return viewport;
    }

    private bool MeasureVisibleRows(double width, double height)
    {
        var first = Math.Max(0, FindRow(Offset.Y) - 1);
        var last = Math.Min(ItemsSource.Count - 1, FindRow(Offset.Y + height) + 1);
        var needed = new HashSet<ConsoleRowId>();
        var changed = false;
        for (var i = first; i <= last; i++)
        {
            needed.Add(ItemsSource[i].Id);
            changed |= MeasureRow(i, width, out _);
        }
        foreach (var id in _realized.Keys.Where(id => !needed.Contains(id)).ToArray()) Recycle(id);
        while (_pool.Count > Math.Max(2, _realized.Count)) _pool.Pop();
        return changed;
    }

    private bool MeasureRow(int index, double width, out double height)
    {
        _rowVisits++;
        var row = ItemsSource[index];
        if (!_realized.TryGetValue(row.Id, out var container))
        {
            container = _pool.TryPop(out var recycled) ? recycled : new ConsoleRowPresenter();
            _realized.Add(row.Id, container);
            Children.Add(container);
            _realizationChanged = true;
            container.Configure(row, _view!, index);
        }
        container.Measure(new(width, double.PositiveInfinity));
        height = _tops[index + 1] - _tops[index];
        if (!_view!.ViewState.ExpandedIds.Contains(row.Id) || Math.Abs(container.DesiredSize.Height - height) <= .01)
            return false;
        height = container.DesiredSize.Height;
        _heights[row.Id] = new(row.TextVersion, MessageWidth, height);
        return true;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ResourcesChanged += ResourcesUpdated;
        ActualThemeVariantChanged += ResourcesUpdated;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ResourcesChanged -= ResourcesUpdated;
        ActualThemeVariantChanged -= ResourcesUpdated;
        base.OnDetachedFromVisualTree(e);
    }

    private void ResourcesUpdated(object? sender, EventArgs e) => InvalidateHeights();
    private void ResourcesUpdated(object? sender, ResourcesChangedEventArgs e) => InvalidateHeights();

    // A zoom scales the row, so it scales the offset inside the first visible row by the same factor.
    internal void ScaleReadingInset(double factor) => _insetScale = factor;

    private void InvalidateHeights()
    {
        // Resource ancestry can disappear before the visual detach notification.
        if (_view is null || !this.TryFindResource("Nvt.Console.List.RowHeight", ActualThemeVariant, out _)) return;
        var wasAtEnd = AtEnd;
        var readingPosition = CaptureReadingPosition();
        _heights.Clear();
        for (var index = 0; index < ItemsSource.Count; index++)
            if (_realized.TryGetValue(ItemsSource[index].Id, out var container)) container.Configure(ItemsSource[index], _view, index);
        RebuildHeights();
        if (_insetScale != 1 && ItemsSource.Count > 0)
        {
            var span = _tops[readingPosition.Index + 1] - _tops[readingPosition.Index];
            readingPosition = (readingPosition.Index, Math.Min(readingPosition.Inset * _insetScale, Math.Max(0, span - 1)));
        }
        _insetScale = 1;
        if (PreservesReadingPosition) RestoreReadingPosition(readingPosition);
        else if (wasAtEnd) ScrollToEnd();
        InvalidateMeasure();
        NotifyGeometryChanged();
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        for (var i = Math.Max(0, FindRow(Offset.Y) - 1); i < ItemsSource.Count; i++)
        {
            _rowVisits++;
            if (_tops[i] > Offset.Y + finalSize.Height + RowHeight) break;
            if (!_realized.TryGetValue(ItemsSource[i].Id, out var container)) continue;
            var y = _tops[i] - Offset.Y;
            container.SetVisibleSlice(Math.Max(0, -y), Math.Min(_tops[i + 1] - _tops[i], finalSize.Height - y));
            container.Arrange(new Rect(0, y, finalSize.Width, _tops[i + 1] - _tops[i]));
        }
        return finalSize;
    }

    private int FindRow(double y)
    {
        var index = Array.BinarySearch(_tops, y);
        if (index < 0) index = ~index - 1;
        return Math.Clamp(index, 0, Math.Max(0, ItemsSource.Count - 1));
    }

    internal int PageTarget(int index, int direction)
    {
        // Offscreen expanded rows can still have single-line estimates. Measure only as far as this page.
        var remaining = Viewport.Height;
        var target = index;
        var changed = false;
        for (var i = direction > 0 ? index : index - 1; i >= 0 && i < ItemsSource.Count; i += direction)
        {
            var height = _tops[i + 1] - _tops[i];
            if (_view!.ViewState.ExpandedIds.Contains(ItemsSource[i].Id))
                changed |= MeasureRow(i, Viewport.Width, out height);
            remaining -= height;
            if (remaining < 0) break;
            target += direction;
        }
        if (changed)
        {
            var reading = CaptureReadingPosition();
            RebuildHeights();
            RestoreReadingPosition(reading);
            NotifyGeometryChanged();
        }
        return target == index ? index + direction : target;
    }

    private (int Index, double Inset) CaptureReadingPosition()
    {
        var index = FindRow(Offset.Y);
        return (index, Offset.Y - _tops[index]);
    }

    private void RestoreReadingPosition((int Index, double Inset) position) =>
        SetScrollOffset(new(0, _tops[position.Index] + position.Inset));

    internal ConsoleReadingAnchor? CaptureAnchor(bool includeOrder = true)
    {
        VerifyAccess();
        if (ItemsSource.Count == 0 || ItemsSource.Projection is not { } projection) return null;
        var index = FindRow(Offset.Y);
        var row = ItemsSource[index];
        var pixel = Offset.Y - _tops[index];
        var text = _realized.TryGetValue(row.Id, out var container) ? container.TextOffsetAt(pixel) : 0;
        if (includeOrder && _rowOrder.IsDefault) _rowOrder = projection.Rows.Select(item => item.Id).ToImmutableArray();
        return new(row.Id, row.LastSequence, text, pixel, projection.Generation, projection.LastSequence,
            includeOrder ? _rowOrder : ImmutableArray<ConsoleRowId>.Empty);
    }

    internal ConsoleReadingAnchor? RestoreAnchor(ConsoleReadingAnchor anchor, ConsoleRowId? successor)
    {
        VerifyAccess();
        var index = -1;
        for (var i = 0; i < ItemsSource.Count; i++) if (ItemsSource[i].Id == anchor.RowId) { index = i; break; }
        var same = index >= 0;
        if (!same && successor is null && _view?.UserScrollPending == true
            && anchor.RowId is not null && ItemsSource.Projection is { } projection)
        {
            // Following projections have no resolved anchor; use the live reading snapshot.
            var order = anchor.RowOrder.IsDefault ? ImmutableArray<ConsoleRowId>.Empty : anchor.RowOrder;
            successor = ConsoleProjector.ResolveReadingAnchor(projection.Rows, anchor, order);
        }
        if (!same && successor is { } id)
            for (var i = 0; i < ItemsSource.Count; i++) if (ItemsSource[i].Id == id) { index = i; break; }
        if (index < 0) return null;
        var pixel = same ? Math.Min(anchor.PixelOffset, Math.Max(0, _tops[index + 1] - _tops[index] - 1)) : 0;
        if (same && anchor.TextOffset > 0 && _realized.TryGetValue(ItemsSource[index].Id, out var container))
            pixel = container.PixelOffsetAt(anchor.TextOffset, pixel);
        SetScrollOffset(new(0, _tops[index] + pixel));
        return anchor with
        {
            RowId = ItemsSource[index].Id,
            Sequence = ItemsSource[index].LastSequence,
            TextOffset = same ? anchor.TextOffset : 0,
            PixelOffset = pixel
        };
    }

    internal void Release()
    {
        VerifyAccess();
        ClearRealized();
        _realizationChanged = false;
        _pool.Clear();
        _heights.Clear();
        _tops = [0];
        _rowOrder = default;
        _configuration = null;
        _view = null;
        ItemsSource.Projection = null;
    }

    private void ClearRealized() { foreach (var id in _realized.Keys.ToArray()) Recycle(id); }

    internal void Reveal(int index, int previous, Key key)
    {
        if (index == previous && key is Key.PageUp or Key.PageDown)
            SetScrollOffset(new(0, Offset.Y + (key == Key.PageDown ? Viewport.Height : -Viewport.Height)));
        else if (_tops[index] < Offset.Y) SetScrollOffset(new(0, _tops[index]));
        else if (_tops[index + 1] > Offset.Y + Viewport.Height)
        {
            var y = _tops[index + 1] - Viewport.Height;
            // Aligning a taller target's bottom can scroll past unread rows at the start of the next page.
            var nextPage = Offset.Y + Viewport.Height;
            if (key == Key.PageDown && _tops[index] < nextPage + Viewport.Height) y = Math.Min(y, nextPage);
            SetScrollOffset(new(0, y));
        }
        InvalidateVisual();
    }
    private void Recycle(ConsoleRowId id)
    {
        var container = _realized[id];
        _realized.Remove(id);
        _realizationChanged = true;
        var focused = container.IsKeyboardFocusWithin;
        Children.Remove(container);
        if (focused) _view?.Focus(NavigationMethod.Pointer);
        container.Release();
        _pool.Push(container);
    }

    internal sealed record HeightMeasurement(long Version, double Width, double Height);
    private sealed record Configuration(ConsoleProjection? Projection, ImmutableHashSet<ConsoleRowId> ExpandedIds,
        ConsoleProjectionOptions TimeOptions, ConsoleTimeMode TimeMode, ConsoleController? Controller);
}
