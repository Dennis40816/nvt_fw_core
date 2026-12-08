// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Nvt.Core.Layout;

namespace Nvt.Core.Avalonia.Primitives;

/// <summary>Wraps children at their desired sizes and optionally balances a single-child last row.</summary>
public sealed class BalancedWrapPanel : Panel
{
    /// <summary>Defines the horizontal spacing between children, defaulting to zero.</summary>
    public static readonly StyledProperty<double> ItemSpacingProperty =
        AvaloniaProperty.Register<BalancedWrapPanel, double>(nameof(ItemSpacing));

    /// <summary>Defines the vertical spacing between rows, defaulting to zero.</summary>
    public static readonly StyledProperty<double> LineSpacingProperty =
        AvaloniaProperty.Register<BalancedWrapPanel, double>(nameof(LineSpacing));

    /// <summary>Defines whether a single-child last row is balanced, defaulting to true.</summary>
    public static readonly StyledProperty<bool> BalanceLastRowProperty =
        AvaloniaProperty.Register<BalancedWrapPanel, bool>(nameof(BalanceLastRow), true);

    static BalancedWrapPanel()
    {
        AffectsMeasure<BalancedWrapPanel>(ItemSpacingProperty, LineSpacingProperty, BalanceLastRowProperty);
    }

    /// <summary>Gets or sets the horizontal spacing between children.</summary>
    public double ItemSpacing
    {
        get => GetValue(ItemSpacingProperty);
        set => SetValue(ItemSpacingProperty, value);
    }

    /// <summary>Gets or sets the vertical spacing between rows.</summary>
    public double LineSpacing
    {
        get => GetValue(LineSpacingProperty);
        set => SetValue(LineSpacingProperty, value);
    }

    /// <summary>Gets or sets whether the preceding row's last child can join a single-child last row.</summary>
    public bool BalanceLastRow
    {
        get => GetValue(BalanceLastRowProperty);
        set => SetValue(BalanceLastRowProperty, value);
    }

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
        {
            child.Measure(Size.Infinity);
        }

        var plan = CalculateLayout(GetVisibleChildren(), availableSize.Width);
        return new Size(plan.Width, plan.Height);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        var children = GetVisibleChildren();
        var plan = CalculateLayout(children, finalSize.Width);
        for (var index = 0; index < plan.Positions.Count; index++)
        {
            var child = children[index];
            var position = plan.Positions[index];
            var desired = child.DesiredSize;
            child.Arrange(new Rect(position.X, position.Y, desired.Width, desired.Height));
        }

        return finalSize;
    }

    private List<Control> GetVisibleChildren()
    {
        return Children
            .Where(static child => child.IsVisible)
            .ToList();
    }

    private WrapLayoutPlan CalculateLayout(IReadOnlyList<Control> children, double availableWidth)
    {
        var sizes = children.Select(static child => (child.DesiredSize.Width, child.DesiredSize.Height)).ToArray();
        return BalancedWrapLayout.Calculate(sizes, availableWidth, ItemSpacing, LineSpacing, BalanceLastRow);
    }
}
