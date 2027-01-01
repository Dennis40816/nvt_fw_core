// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Input;
using Nvt.Core.Inputs;

namespace Nvt.Core.Avalonia.Inputs;

/// <summary>A decimal input with live text updates, wheel steps and a draggable border.</summary>
public sealed partial class NumberScrubber
{
    private decimal _wheelRemainder;
    private int _lastWheelDirection;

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
        ApplyAdjustment(DecimalInputRules.ApplyDrag(session.StartValue, deltaPixels, ScrubPixelsPerStep,
            SmallChange, SnapToStep, Minimum, Maximum));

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
        if (SnapToStep)
        {
            // Rounding a half step can leave a remainder opposite to the wheel direction.
            var direction = Math.Sign(steps);
            var total = direction == _lastWheelDirection ? _wheelRemainder + steps : steps;
            _lastWheelDirection = direction;
            steps = DecimalInputRules.RoundSteps(total);
            _wheelRemainder = total - steps;
        }

        ApplyAdjustment(DecimalInputRules.ApplySteps(Value, steps, SmallChange, snapToStep: false,
            Minimum, Maximum));
    }

    private void ApplyAdjustment(decimal? value)
    {
        if (value is { } adjusted)
        {
            SetCurrentValue(ValueProperty, adjusted);
            UpdateTextFromValue(force: true);
            // A Value observer may already have refreshed the text by clearing IsMixed.
            _showingSnappedAdjustment = SnapToStep;
        }
    }
}
