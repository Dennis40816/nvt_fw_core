// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Nvt.Core.Avalonia.Focus;

/// <summary>Moves keyboard focus to a control on reveal without showing a keyboard focus ring.</summary>
/// <remarks>Uses unspecified navigation; Tab or arrow-key navigation shows the focus ring.</remarks>
public sealed class FocusOnRevealBehavior : AvaloniaObject
{
    /// <summary>Enables focus transfer when the attached control becomes visible.</summary>
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<FocusOnRevealBehavior, Control, bool>("IsEnabled");

    /// <summary>Marks a surface that, while it is shown, keeps reveals outside it from taking the keyboard.</summary>
    public static readonly AttachedProperty<bool> KeepsFocusProperty =
        AvaloniaProperty.RegisterAttached<FocusOnRevealBehavior, Control, bool>("KeepsFocus");

    static FocusOnRevealBehavior()
    {
        _ = IsEnabledProperty.Changed.AddClassHandler<Control>(OnIsEnabledChanged);
    }

    private FocusOnRevealBehavior()
    {
    }

    /// <summary>Gets whether reveal focus is enabled.</summary>
    public static bool GetIsEnabled(AvaloniaObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element.GetValue(IsEnabledProperty);
    }

    /// <summary>Sets whether reveal focus is enabled.</summary>
    public static void SetIsEnabled(AvaloniaObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        _ = element.SetValue(IsEnabledProperty, value);
    }

    /// <summary>Gets whether the surface keeps reveals outside it from taking focus.</summary>
    public static bool GetKeepsFocus(AvaloniaObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element.GetValue(KeepsFocusProperty);
    }

    /// <summary>Sets whether the surface keeps reveals outside it from taking focus.</summary>
    public static void SetKeepsFocus(AvaloniaObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        _ = element.SetValue(KeepsFocusProperty, value);
    }

    private static void OnIsEnabledChanged(Control control, AvaloniaPropertyChangedEventArgs e)
    {
        control.PropertyChanged -= Control_OnPropertyChanged;
        control.AttachedToVisualTree -= Control_OnAttachedToVisualTree;
        if (e.NewValue is true)
        {
            control.PropertyChanged += Control_OnPropertyChanged;
            control.AttachedToVisualTree += Control_OnAttachedToVisualTree;
        }
    }

    private static void Control_OnAttachedToVisualTree(
        object? sender,
        VisualTreeAttachmentEventArgs e)
    {
        if (sender is Control control)
        {
            QueueFocus(control);
        }
    }

    private static void Control_OnPropertyChanged(
        object? sender,
        AvaloniaPropertyChangedEventArgs e)
    {
        if (sender is Control control &&
            e.Property == Visual.IsVisibleProperty &&
            e.NewValue is true)
        {
            QueueFocus(control);
        }
    }

    private static void QueueFocus(Control control)
    {
        Dispatcher.UIThread.Post(
            () => FocusIfAvailable(control),
            DispatcherPriority.Input);
    }

    private static void FocusIfAvailable(Control control)
    {
        if (GetIsEnabled(control) &&
            control.IsEffectivelyVisible &&
            control.IsEffectivelyEnabled &&
            control.Focusable &&
            !IsFocusKeptElsewhere(control))
        {
            _ = control.Focus(NavigationMethod.Unspecified);
        }
    }

    private static bool IsFocusKeptElsewhere(Control control)
    {
        // A shown surface counts even before it has focus: it may open after this reveal was queued.
        // A surface under a blocking modal is disabled, so reveals inside that modal still work.
        return TopLevel.GetTopLevel(control) is { } window &&
            window.GetVisualDescendants().OfType<Control>().Any(surface => GetKeepsFocus(surface) &&
                surface.IsEffectivelyVisible && surface.IsEffectivelyEnabled && !surface.IsVisualAncestorOf(control));
    }
}
