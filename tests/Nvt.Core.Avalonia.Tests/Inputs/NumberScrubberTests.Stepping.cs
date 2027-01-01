// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Nvt.Core.Avalonia.Inputs;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Inputs;

/// <summary>Characterizes wheel input, drag rounding and pointer capture lifecycle.</summary>
public sealed partial class NumberScrubberTests
{
    /// <summary>Page keys remain unhandled and do not introduce large-step behavior.</summary>
    [AvaloniaTheory]
    [InlineData(Key.PageUp)]
    [InlineData(Key.PageDown)]
    public void PageKeysLeaveValueUnchanged(Key key)
    {
        var control = new NumberScrubber { Value = 4m, SmallChange = 0.5m };
        Assert.False(Press(Input(control), key).Handled);
        Drain();
        Assert.Equal(4m, control.Value);
        Assert.Equal("4", Input(control).Text);
    }

    /// <summary>Wheel input keeps the Alt gate, fractional rounding and handled state.</summary>
    [AvaloniaTheory]
    [InlineData(true, KeyModifiers.None, 1d, true, "4", false)]
    [InlineData(true, KeyModifiers.Alt, 1d, true, "4.5", true)]
    [InlineData(true, KeyModifiers.Alt | KeyModifiers.Shift, -1d, true, "3.5", true)]
    [InlineData(false, KeyModifiers.None, 2d, true, "5", true)]
    [InlineData(false, KeyModifiers.Alt, -2d, true, "3", true)]
    [InlineData(false, KeyModifiers.None, 0d, true, "4", false)]
    [InlineData(false, KeyModifiers.None, 0.49d, true, "4", true)]
    [InlineData(false, KeyModifiers.None, 0.5d, true, "4.5", true)]
    [InlineData(false, KeyModifiers.None, -0.5d, true, "3.5", true)]
    [InlineData(false, KeyModifiers.None, 0.5d, false, "4.25", true)]
    [InlineData(false, KeyModifiers.None, -0.5d, false, "3.75", true)]
    public void WheelKeepsFrozenStepsAndAltRequirement(bool requireAlt, KeyModifiers modifiers,
        double delta, bool snap, string expectedValue, bool handled)
    {
        var control = new NumberScrubber
        {
            Value = 4m,
            SmallChange = 0.5m,
            RequireAltForWheel = requireAlt,
            SnapToStep = snap,
        };
        PointerWheelEventArgs args = Wheel(control, delta, modifiers);
        Assert.Equal(Parse(expectedValue), control.Value);
        Assert.Equal(expectedValue, Input(control).Text);
        Assert.Equal(handled, args.Handled);
    }

    /// <summary>Ten touchpad deltas make one step, with the first adjustment at the half step.</summary>
    [AvaloniaTheory]
    [InlineData(0.1, 1)]
    [InlineData(-0.1, -1)]
    public void SnappedWheelCarriesFractionalSteps(double delta, int direction)
    {
        var control = new NumberScrubber { SmallChange = 3m };
        using var host = new ScrubberHost(control);
        Assert.True(Input(control).Focus());
        for (int part = 1; part <= 10; part++)
        {
            Assert.True(Wheel(control, delta, KeyModifiers.Alt).Handled);
            Drain();
            Assert.Equal(part < 5 ? 0m : direction * 3m, control.Value);
        }
    }

    /// <summary>Reversing the wheel starts fresh on either side of the half-step threshold.</summary>
    [AvaloniaTheory]
    [InlineData(0.5, -1, 100, 97)]
    [InlineData(-0.4, 0.5, 99, 100)]
    public void ReversingWheelDropsFractionalSteps(double first, double reverse, int intermediate, int expected)
    {
        var control = new NumberScrubber { Value = 99m, SmallChange = 3m, Maximum = 100m };
        Wheel(control, first, KeyModifiers.Alt);
        Assert.Equal(intermediate, control.Value);
        Wheel(control, reverse, KeyModifiers.Alt);
        Assert.Equal(expected, control.Value);
    }

    /// <summary>Typing clears partial wheel steps even before the edit is committed.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TextEditDropsFractionalWheelSteps(bool commit)
    {
        var control = new NumberScrubber();
        TextBox input = Input(control);
        FocusInput(input);
        Wheel(control, 0.4, KeyModifiers.Alt);
        Type(input, "10");
        if (commit)
        {
            Press(input, Key.Enter);
            Drain();
        }

        Assert.Equal(10m, control.Value);
        Wheel(control, 0.1, KeyModifiers.Alt);
        Assert.Equal(10m, control.Value);
    }

    /// <summary>Changing the step or turning snapping off clears a partial wheel step.</summary>
    [AvaloniaFact]
    public void WheelFractionsStayWithTheirStepSettings()
    {
        var control = new NumberScrubber();
        Wheel(control, 0.4, KeyModifiers.Alt);
        control.SnapToStep = false;
        Wheel(control, 0.25, KeyModifiers.Alt);
        Assert.Equal(0.25m, control.Value);

        control.SnapToStep = true;
        Wheel(control, 0.4, KeyModifiers.Alt);
        Assert.Equal(0.25m, control.Value);
        control.SmallChange = 2m;
        Wheel(control, 0.1, KeyModifiers.Alt);
        Assert.Equal(0.25m, control.Value);
        Wheel(control, 0.4, KeyModifiers.Alt);
        Assert.Equal(2.25m, control.Value);
    }

    /// <summary>Only a new edit can snap the displayed bound back to a multiple of the step.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SnappedWheelAndDragKeepTheClampedValueUntilEdited(bool drag)
    {
        var source = new BoundRangeSource { Value = 99m };
        var control = new NumberScrubber { SmallChange = 3m, Maximum = 100m };
        using var binding = control.Bind(NumberScrubber.ValueProperty,
            new Binding(nameof(BoundRangeSource.Value)) { Source = source });
        using var host = new ScrubberHost(control);
        TextBox input = Input(control);
        Assert.True(input.Focus());

        if (drag)
        {
            using var pointer = new Pointer(1, PointerType.Mouse, true);
            PressArea(control, pointer);
            MoveArea(control, pointer, 6);
            ReleaseArea(control, pointer);
        }
        else
        {
            Wheel(control, 1, KeyModifiers.Alt);
        }

        Assert.Equal(100m, control.Value);
        Drain();
        Assert.Equal("100", input.Text);
        Assert.Equal(100m, source.Value);
        Assert.Equal(100m, control.Value);

        Type(input, "10");
        Assert.Equal(9m, source.Value);
        Type(input, "100");
        Assert.Equal(99m, source.Value);
    }

    /// <summary>A host can clear IsMixed during the value notification without undoing the wheel step.</summary>
    [AvaloniaTheory]
    [InlineData(99, "100")]
    [InlineData(10, "13")]
    public void SnappedWheelKeepsValueWhenHostClearsIsMixed(int start, string expected)
    {
        var control = new NumberScrubber { Value = start, SmallChange = 3m, Maximum = 100m, IsMixed = true };
        using var host = new ScrubberHost(control);
        TextBox input = Input(control);
        Assert.True(input.Focus());
        Drain();
        control.PropertyChanged += (_, e) =>
        {
            if (e.Property == NumberScrubber.ValueProperty)
            {
                control.IsMixed = false;
            }
        };

        Wheel(control, 1, KeyModifiers.Alt);
        Assert.False(control.IsMixed);
        Assert.Equal(Parse(expected), control.Value);
        Drain();
        Assert.Equal(Parse(expected), control.Value);
        Assert.Equal(expected, input.Text);
    }

    /// <summary>Wheel input bubbles from descendants, respects read-only and clamps finite bounds.</summary>
    [AvaloniaFact]
    public void WheelBubblesClampsAndRespectsReadOnly()
    {
        var control = new NumberScrubber { Value = 2m, Minimum = -1m, Maximum = 3m };
        using var host = new ScrubberHost(control);
        using var pointer = new Pointer(1, PointerType.Mouse, true);
        var args = new PointerWheelEventArgs(Input(control), pointer, control, default, 0,
            new PointerPointProperties(), KeyModifiers.Alt, new Vector(0, 8));
        Input(control).RaiseEvent(args);
        Assert.True(args.Handled);
        Assert.Equal(3m, control.Value);
        Assert.Equal("3", Input(control).Text);
        Wheel(control, -10, KeyModifiers.Alt);
        Assert.Equal(-1m, control.Value);
        Assert.Equal("-1", Input(control).Text);
        control.IsReadOnly = true;
        Assert.False(Wheel(control, 1, KeyModifiers.Alt).Handled);
        Assert.Equal(-1m, control.Value);
    }

    /// <summary>Nonpositive SmallChange disables stepping while still handling eligible wheel events.</summary>
    [AvaloniaTheory]
    [InlineData("0")]
    [InlineData("-1")]
    public void NonpositiveStepDisablesWheelAndDrag(string step)
    {
        var control = new NumberScrubber { Value = 4m, SmallChange = Parse(step) };
        Assert.True(Wheel(control, 1, KeyModifiers.Alt).Handled);
        using var host = new ScrubberHost(control);
        using var pointer = new Pointer(1, PointerType.Mouse, true);
        PressArea(control, pointer);
        MoveArea(control, pointer, 12);
        ReleaseArea(control, pointer);
        Assert.Equal(4m, control.Value);
        Assert.Equal("4", Input(control).Text);
    }

    /// <summary>Dragging is measured from the starting value, rounds away from zero, and ignores horizontal motion.</summary>
    [AvaloniaTheory]
    [InlineData(6d, 2.94d, true, "4")]
    [InlineData(6d, 3d, true, "4.5")]
    [InlineData(6d, -3d, true, "3.5")]
    [InlineData(6d, 12d, true, "5")]
    [InlineData(6d, -12d, true, "3")]
    [InlineData(6d, 3d, false, "4.25")]
    [InlineData(12d, 6d, true, "4.5")]
    [InlineData(0d, 0.5d, true, "4.5")]
    [InlineData(-6d, 1d, true, "4.5")]
    public void DragKeepsFrozenPixelSteps(double pixelsPerStep, double verticalPixels,
        bool snap, string expectedValue)
    {
        var control = new NumberScrubber
        {
            Value = 4m,
            SmallChange = 0.5m,
            SnapToStep = snap,
            ScrubPixelsPerStep = pixelsPerStep,
        };
        using var host = new ScrubberHost(control);
        using var pointer = new Pointer(1, PointerType.Mouse, true);
        Assert.True(PressArea(control, pointer).Handled);
        Assert.Same(Area(control), pointer.Captured);
        Assert.Contains("focused", Root(control).Classes);
        Assert.True(MoveArea(control, pointer, verticalPixels).Handled);
        Assert.Equal(Parse(expectedValue), control.Value);
        Assert.Equal(expectedValue, Input(control).Text);
        MoveArea(control, pointer, 0, 40);
        Assert.Equal(4m, control.Value);
        Assert.Equal("4", Input(control).Text);
        ReleaseArea(control, pointer);
        Assert.Null(pointer.Captured);
        Assert.False(MoveArea(control, pointer, 12).Handled);
        Assert.Equal(4m, control.Value);
    }

    /// <summary>Actual capture loss ends dragging, keeps the last value and prevents later movement updates.</summary>
    [AvaloniaFact]
    public void CaptureLossEndsDragAndNextDragStartsFromCurrentValue()
    {
        var control = new NumberScrubber { Value = 4m, Minimum = 0m, Maximum = 6m };
        using var host = new ScrubberHost(control);
        using var pointer = new Pointer(1, PointerType.Mouse, true);
        PressArea(control, pointer);
        MoveArea(control, pointer, 60);
        Assert.Equal(6m, control.Value);
        pointer.Capture(null);
        Assert.Null(pointer.Captured);
        Assert.False(MoveArea(control, pointer, -60).Handled);
        Assert.Equal(6m, control.Value);
        Assert.Contains("focused", Root(control).Classes);
        PressArea(control, pointer);
        MoveArea(control, pointer, -6);
        Assert.Equal(5m, control.Value);
        ReleaseArea(control, pointer);
        Assert.Equal("5", Input(control).Text);
    }

    /// <summary>Read-only or non-left-button presses never capture or start a drag.</summary>
    [AvaloniaFact]
    public void ReadOnlyAndNonLeftPressDoNotStartDrag()
    {
        var control = new NumberScrubber { Value = 4m, IsReadOnly = true };
        using var host = new ScrubberHost(control);
        using var pointer = new Pointer(1, PointerType.Mouse, true);
        Assert.False(PressArea(control, pointer).Handled);
        Assert.Null(pointer.Captured);
        Assert.False(MoveArea(control, pointer, 12).Handled);
        Assert.Equal(4m, control.Value);
        control.IsReadOnly = false;
        Assert.False(PressArea(control, pointer, false).Handled);
        Assert.Null(pointer.Captured);
        MoveArea(control, pointer, 12);
        Assert.Equal(4m, control.Value);
    }

    /// <summary>The source only checks read-only at press; changing it during capture keeps the active drag.</summary>
    [AvaloniaFact]
    public void ReadOnlyChangeDuringCapturedDragKeepsSourceBehavior()
    {
        var control = new NumberScrubber { Value = 4m };
        using var host = new ScrubberHost(control);
        using var pointer = new Pointer(1, PointerType.Mouse, true);
        PressArea(control, pointer);
        control.IsReadOnly = true;
        MoveArea(control, pointer, 6);
        Assert.Equal(5m, control.Value);
        Assert.Equal("5", Input(control).Text);
        ReleaseArea(control, pointer);
        Assert.Null(pointer.Captured);
    }

    /// <summary>Drag arithmetic also preserves overflow before clamping at the decimal endpoints.</summary>
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void DragOverflowAtDecimalEndpointsIsPreserved(bool positive)
    {
        var control = new NumberScrubber { Value = positive ? decimal.MaxValue : decimal.MinValue };
        using var host = new ScrubberHost(control);
        using var pointer = new Pointer(1, PointerType.Mouse, true);
        PressArea(control, pointer);
        Assert.Throws<OverflowException>(() => MoveArea(control, pointer, positive ? 6 : -6));
        Assert.Equal(positive ? decimal.MaxValue : decimal.MinValue, control.Value);
        ReleaseArea(control, pointer);
    }

    private sealed class ScrubberHost : IDisposable
    {
        private readonly Window _window;
        public ScrubberHost(NumberScrubber control)
        {
            _window = Host(control);
            _window.Show();
            Drain();
        }
        public void Dispose() => _window.Close();
    }

    private static PointerWheelEventArgs Wheel(NumberScrubber control, double delta, KeyModifiers modifiers)
    {
        using var pointer = new Pointer(1, PointerType.Mouse, true);
        var args = new PointerWheelEventArgs(control, pointer, control, default, 0,
            new PointerPointProperties(), modifiers, new Vector(0, delta));
        control.RaiseEvent(args);
        return args;
    }
    private static PointerPressedEventArgs PressArea(NumberScrubber control, Pointer pointer, bool left = true)
    {
        var properties = new PointerPointProperties(left ? RawInputModifiers.LeftMouseButton :
            RawInputModifiers.RightMouseButton, left ? PointerUpdateKind.LeftButtonPressed :
            PointerUpdateKind.RightButtonPressed);
        var args = new PointerPressedEventArgs(Area(control), pointer, control, new Point(10, 60),
            0, properties, KeyModifiers.None, 1);
        Area(control).RaiseEvent(args);
        return args;
    }
    private static PointerEventArgs MoveArea(NumberScrubber control, Pointer pointer, double pixels,
        double horizontalPixels = 0)
    {
        var args = new PointerEventArgs(InputElement.PointerMovedEvent, Area(control), pointer, control,
            new Point(10 + horizontalPixels, 60 - pixels), 0, new PointerPointProperties(), KeyModifiers.None);
        Area(control).RaiseEvent(args);
        return args;
    }
    private static void ReleaseArea(NumberScrubber control, Pointer pointer)
    {
        var args = new PointerReleasedEventArgs(Area(control), pointer, control, new Point(10, 60),
            0, new PointerPointProperties(), KeyModifiers.None, MouseButton.Left);
        Area(control).RaiseEvent(args);
    }
}
