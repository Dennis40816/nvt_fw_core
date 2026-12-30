// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Nvt.Core.Avalonia.Inputs;
using Xunit;
using static Nvt.Core.Avalonia.Tests.Panels.CollapsiblePanelTests;

namespace Nvt.Core.Avalonia.Tests.Inputs;

/// <summary>Ports generic tooltip coverage and pins mixed, read-only and styled display states.</summary>
public sealed partial class NumberScrubberTests
{
    /// <summary>The hint is opt-in; the unclassified drag border child paints nothing and only null or empty hides the hint.</summary>
    [AvaloniaFact]
    public void ScrubHintIsOptionalAndDragAreaChildPaintsNothingByDefault()
    {
        var control = new NumberScrubber();
        Border area = Area(control);
        Assert.Null(ToolTip.GetTip(area));
        AssertUnstyledGrip(area);
        control.ScrubHint = "Synthetic drag hint";
        Assert.Equal("Synthetic drag hint", ToolTip.GetTip(area));
        control.ScrubHint = "";
        Assert.Null(ToolTip.GetTip(area));
        control.ScrubHint = " ";
        Assert.Equal(" ", ToolTip.GetTip(area));
        control.ScrubHint = null;
        Assert.Null(ToolTip.GetTip(area));
    }

    /// <summary>Ports the whole-control tooltip assertions from NFH's target-cap smoke test with synthetic text.</summary>
    [AvaloniaFact]
    public void WholeControlAndDragAreaTooltipsKeepSeparateContent()
    {
        var control = new NumberScrubber { Value = 128m, Maximum = 255m, ScrubHint = "Synthetic drag hint" };
        var tip = new TextBlock { Text = "Synthetic value hint" };
        ToolTip.SetTip(control, tip);
        Window window = Host(control);
        try
        {
            window.Show();
            Drain();
            Assert.Equal("Synthetic value hint", Assert.IsType<TextBlock>(ToolTip.GetTip(control)).Text);
            Assert.Equal("Synthetic drag hint", ToolTip.GetTip(Area(control)));
            ToolTip.SetIsOpen(control, true);
            Drain();
            Assert.True(ToolTip.GetIsOpen(control));
            ToolTip.SetIsOpen(control, false);
            ToolTip.SetIsOpen(Area(control), true);
            Drain();
            Assert.True(ToolTip.GetIsOpen(Area(control)));
        }
        finally
        {
            ToolTip.SetIsOpen(control, false);
            ToolTip.SetIsOpen(Area(control), false);
            window.Close();
        }
    }

    /// <summary>Focus loss and Enter refresh the read-only display without snapping the bound value.</summary>
    [AvaloniaFact]
    public void ReadOnlyFocusLossAndEnterKeepTheBoundValue()
    {
        var source = new BoundRangeSource { Value = 2.5m };
        var control = new NumberScrubber { IsReadOnly = true };
        using IDisposable binding = control.Bind(NumberScrubber.ValueProperty,
            new Binding(nameof(BoundRangeSource.Value)) { Source = source });
        TextBox input = Input(control);
        var other = new TextBox();
        Window window = Host(new StackPanel { Children = { other, control } });
        try
        {
            window.Show();
            Assert.True(other.Focus());
            Drain();
            Assert.Equal("2.5", input.Text);
            int changes = 0;
            source.PropertyChanged += (_, _) => changes++;

            Assert.True(input.Focus(NavigationMethod.Tab));
            Assert.True(other.Focus(NavigationMethod.Tab));
            Drain();
            Assert.Equal(2.5m, control.Value);
            Assert.Equal(2.5m, source.Value);
            Assert.Equal(0, changes);

            Assert.True(input.Focus());
            Assert.True(Press(input, Key.Enter).Handled);
            Drain();
            Assert.Equal(2.5m, control.Value);
            Assert.Equal(2.5m, source.Value);
            Assert.Equal(0, changes);

            source.Value = 4.5m;
            Assert.Equal("2.5", input.Text);
            Assert.True(Press(input, Key.Enter).Handled);
            Drain();
            Assert.Equal("4.5", input.Text);
            Assert.Equal(4.5m, control.Value);
            Assert.Equal(4.5m, source.Value);
            Assert.Equal(1, changes);

            Assert.True(other.Focus());
            Drain();
            Assert.Equal("4.5", input.Text);
            Assert.Equal(4.5m, source.Value);
            Assert.Equal(1, changes);

            Assert.True(input.Focus());
            source.Value = 2.5m;
            Assert.Equal("4.5", input.Text);
            Assert.True(other.Focus());
            Drain();
            Assert.Equal("2.5", input.Text);
            Assert.Equal(2.5m, control.Value);
            Assert.Equal(2.5m, source.Value);
            Assert.Equal(2, changes);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Enter and focus loss on text the user never changed keep a newer bound value.</summary>
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void UneditedCommitKeepsANewerBoundValue(bool enter)
    {
        var source = new BoundRangeSource { Value = 4m };
        var control = new NumberScrubber();
        using IDisposable binding = control.Bind(NumberScrubber.ValueProperty,
            new Binding(nameof(BoundRangeSource.Value)) { Source = source, Mode = BindingMode.TwoWay });
        TextBox input = Input(control);
        var other = new TextBox();
        Window window = Host(new StackPanel { Children = { other, control } });
        try
        {
            window.Show();
            Assert.True(input.Focus());
            Drain();
            source.Value = 9m;
            Drain();

            if (enter)
            {
                Assert.True(Press(input, Key.Enter).Handled);
            }
            else
            {
                Assert.True(other.Focus(NavigationMethod.Tab));
            }
            Drain();

            Assert.Equal(9m, source.Value);
            Assert.Equal(9m, control.Value);
            Assert.Equal("9", input.Text);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>A queued text change from the control's own write does not put an old value back into a read-only input.</summary>
    [AvaloniaFact]
    public void ReadOnlyQueuedTextChangeKeepsANewerValue()
    {
        var control = new NumberScrubber { IsReadOnly = true, IsMixed = true, Value = 7m };
        TextBox input = Input(control);
        Window window = Host(control);
        try
        {
            window.Show();
            Assert.True(input.Focus());
            Drain();

            control.IsMixed = false;
            control.Value = 9m;
            Drain();

            Assert.Equal(9m, control.Value);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Mixed input clears on focus, updates Value live and keeps the mixed flag through commit and Escape.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MixedAndReadOnlyDisplaysKeepSourceStates(bool readOnly)
    {
        var control = new NumberScrubber { Value = 7m, IsMixed = true, IsReadOnly = readOnly };
        TextBox input = Input(control);
        Assert.Equal("*", input.Text);
        Assert.Equal(readOnly, input.IsReadOnly);
        Assert.Equal(!readOnly, Area(control).IsHitTestVisible);
        Assert.True(control.IsEnabled);
        Assert.True(input.IsEnabled);
        FocusInput(input);
        Drain();
        Assert.Equal("", input.Text);
        Assert.Equal(7m, control.Value);
        // A programmatic Text change still invokes the live handler when read-only, as in NFH.
        Type(input, "2.5");
        Assert.Equal(3m, control.Value);
        Assert.Equal("2.5", input.Text);
        Press(input, Key.Enter);
        Drain();
        Assert.Equal("*", input.Text);
        Assert.Equal(3m, control.Value);
        Assert.True(control.IsMixed);
        Type(input, "4");
        Press(input, Key.Escape);
        Drain();
        Assert.Equal("*", input.Text);
        Assert.Equal(4m, control.Value);
        input.RaiseEvent(new FocusChangedEventArgs(InputElement.LostFocusEvent));
        Drain();
        Assert.Equal("*", input.Text);
        control.IsMixed = false;
        Drain();
        Assert.Equal("4", input.Text);
        control.IsReadOnly = !readOnly;
        Assert.Equal(!readOnly, input.IsReadOnly);
        Assert.Equal(readOnly, Area(control).IsHitTestVisible);
    }

    /// <summary>Compiled base styles use the existing light and dark tokens and keep the source geometry.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void StylesKeepGeometryAndResolveExistingThemeTokens(bool dark)
    {
        var control = new NumberScrubber();
        Window window = Host(control);
        window.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        try
        {
            window.Show();
            Drain();
            Assert.Equal(30d, control.Height);
            Assert.Equal(30d, control.MinHeight);
            Assert.Equal(new CornerRadius(10), Root(control).CornerRadius);
            Assert.Equal(new Thickness(1), Root(control).BorderThickness);
            Assert.True(Root(control).ClipToBounds);
            Assert.Equal(6d, Area(control).Width);
            Assert.Equal(new CornerRadius(0, 10, 10, 0), Area(control).CornerRadius);
            Assert.Equal(new Thickness(1, 0, 0, 0), Area(control).BorderThickness);
            AssertUnstyledGrip(Area(control));
            Assert.Equal(new Thickness(6, 2), Input(control).Padding);
            Assert.Equal(new Thickness(0), Input(control).BorderThickness);
            Assert.Null(Input(control).FocusAdorner);
            Assert.Equal(new CornerRadius(0), Input(control).CornerRadius);
            Root(control).Classes.Remove("focused");
            AssertBrush(Root(control).Background, "NfcSurfaceBrush", dark);
            AssertBrush(Root(control).BorderBrush, "NfcBorderBrush", dark);
            AssertBrush(Area(control).Background, "NfcBorderBrush", dark);
            AssertBrush(Area(control).BorderBrush, "NfcBorderMutedBrush", dark);
            Assert.True(Input(control).Focus());
            FocusInput(Input(control));
            AssertBrush(Root(control).Background, "NfcSelectionSurfaceBrush", dark);
            AssertBrush(Root(control).BorderBrush, "NfcAccentBrush", dark);
            Assert.Equal(new Thickness(0), Input(control).BorderThickness);
            Assert.Null(Input(control).FocusAdorner);
        }
        finally { window.Close(); }
    }

    private static void AssertUnstyledGrip(Border area)
    {
        Border grip = Assert.IsType<Border>(area.Child);
        Assert.Equal("InlineGrip", grip.Name);
        Assert.Null(grip.Background);
        Assert.Null(grip.BorderBrush);
        Assert.Equal(new Thickness(0), grip.BorderThickness);
        Assert.Null(grip.Child);
        Assert.False(grip.IsHitTestVisible);
    }
}
