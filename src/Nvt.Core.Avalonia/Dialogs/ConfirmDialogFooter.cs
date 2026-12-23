// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;

namespace Nvt.Core.Avalonia.Dialogs;

/// <summary>Keeps short action groups on one row and gives wrapping actions a full row when needed.</summary>
internal sealed class ConfirmDialogFooter : Grid
{
    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        Control leading = Children[0];
        var actions = (WrapPanel)Children[1];
        leading.Measure(Size.Infinity);
        actions.Measure(Size.Infinity);
        bool separateRows = leading.IsVisible && leading.DesiredSize.Width + actions.DesiredSize.Width > availableSize.Width;
        RowSpacing = separateRows ? actions.LineSpacing : 0;
        SetColumnSpan(leading, separateRows ? 2 : 1);
        SetColumn(actions, separateRows ? 0 : 1);
        SetColumnSpan(actions, separateRows ? 2 : 1);
        SetRow(actions, separateRows ? 1 : 0);
        return base.MeasureOverride(availableSize);
    }
}
