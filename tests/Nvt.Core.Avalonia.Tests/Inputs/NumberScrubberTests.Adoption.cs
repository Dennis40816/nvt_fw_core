// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Nvt.Core.Avalonia.Inputs;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Inputs;

/// <summary>Pins the opt-in NFH contracts and accessible editor name.</summary>
public sealed partial class NumberScrubberTests
{
    /// <summary>Bound names reach the editor before display, update live and clear through UI Automation.</summary>
    [AvaloniaFact]
    public void AccessibleNameTracksBindingAndClearing()
    {
        var control = new NumberScrubber();
        var source = new Border { Tag = "Gain" };
        using var binding = control.Bind(AutomationProperties.NameProperty,
            new Binding(nameof(Control.Tag)) { Source = source });
        Assert.Equal("Gain", AutomationProperties.GetName(Input(control)));
        using var host = new ScrubberHost(control);
        Assert.True(Input(control).Focus());
        var peer = ControlAutomationPeer.CreatePeerForElement(Input(control))!;
        Assert.Equal("Gain", peer.GetName());
        source.Tag = "Width";
        Assert.Equal("Width", peer.GetName());
        source.Tag = null;
        Assert.True(string.IsNullOrEmpty(peer.GetName()));
        AutomationProperties.SetName(control, "Height");
        Assert.Equal("Height", peer.GetName());
        control.ClearValue(AutomationProperties.NameProperty);
        Assert.True(string.IsNullOrEmpty(peer.GetName()));
    }

    /// <summary>Whole drag steps round from an unsnapped origin while typing and fractional wheel input stay precise.</summary>
    [AvaloniaFact]
    public void WholeDragStepsLeaveTextAndWheelUnsnapped()
    {
        Assert.False(new NumberScrubber().WholeDragSteps);
        var control = new NumberScrubber
        {
            Value = 41.2345m,
            SmallChange = 0.01m,
            FormatString = "0.0000",
            SnapToStep = false,
            WholeDragSteps = true,
        };
        using var host = new ScrubberHost(control);
        using var pointer = new Pointer(1, PointerType.Mouse, true);
        PressArea(control, pointer);
        MoveArea(control, pointer, 7);
        Assert.Equal(41.2445m, control.Value);
        MoveArea(control, pointer, 2);
        Assert.Equal(41.2345m, control.Value);
        MoveArea(control, pointer, -3);
        Assert.Equal(41.2245m, control.Value);
        ReleaseArea(control, pointer);
        Type(Input(control), "41.2345");
        Press(Input(control), Key.Enter);
        Drain();
        Assert.Equal(41.2345m, control.Value);
        Wheel(control, 0.5d, KeyModifiers.Alt);
        Assert.Equal(41.2395m, control.Value);
        control.WholeDragSteps = false;
        PressArea(control, pointer);
        MoveArea(control, pointer, 3);
        Assert.Equal(41.2445m, control.Value);
        ReleaseArea(control, pointer);
    }

    /// <summary>A nondefault bound value initializes before display and survives editing and reopening.</summary>
    [AvaloniaFact]
    public void BoundValueInitializesAndReopensAfterLiveEditing()
    {
        var source = new NumberScrubber { Value = 1700m };
        foreach (decimal expected in new[] { 1700m, 2300m })
        {
            var control = new NumberScrubber();
            using var binding = control.Bind(NumberScrubber.ValueProperty,
                new Binding(nameof(NumberScrubber.Value)) { Source = source, Mode = BindingMode.TwoWay });
            Assert.Equal(expected.ToString(System.Globalization.CultureInfo.InvariantCulture), Input(control).Text);
            using var host = new ScrubberHost(control);
            Assert.True(Input(control).Focus());
            Type(Input(control), "2300");
            Assert.Equal(2300m, source.Value);
        }
    }
}
