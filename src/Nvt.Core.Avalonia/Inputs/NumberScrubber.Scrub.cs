// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Input;
using Nvt.Core.Inputs;

namespace Nvt.Core.Avalonia.Inputs;

/// <summary>A decimal input with live text updates, wheel steps and a draggable border.</summary>
public sealed partial class NumberScrubber
{
    private void OnScrubAreaPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (IsReadOnly || _scrubArea is null)
        {
            return;
        }

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _scrubSession = new ScrubSession(e.GetPosition(this), Value);
        e.Pointer.Capture(_scrubArea);
        _inputBox?.Focus();
        SetFocused(true);
        e.Handled = true;
    }

    private void OnScrubAreaPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_scrubSession is not { } session)
        {
            return;
        }

        var current = e.GetPosition(this);
        var deltaPixels = session.StartPoint.Y - current.Y;
        if (DecimalInputRules.ApplyDrag(session.StartValue, deltaPixels, ScrubPixelsPerStep,
            SmallChange, SnapToStep, WholeDragSteps, Minimum, Maximum) is { } value)
        {
            SetCurrentValue(ValueProperty, value);
            UpdateTextFromValue(force: true);
        }

        e.Handled = true;
    }

    private void OnScrubAreaPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_scrubArea is not null && e.Pointer.Captured == _scrubArea)
        {
            e.Pointer.Capture(null);
        }

        _scrubSession = null;
        SetFocused(_inputBox?.IsFocused ?? false);
    }

    private void OnScrubAreaPointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        _scrubSession = null;
        SetFocused(_inputBox?.IsFocused ?? false);
    }

    private void StepBy(decimal steps)
    {
        if (DecimalInputRules.ApplySteps(Value, steps, SmallChange, SnapToStep,
            Minimum, Maximum) is { } value)
        {
            SetCurrentValue(ValueProperty, value);
            UpdateTextFromValue(force: true);
        }
    }
}
