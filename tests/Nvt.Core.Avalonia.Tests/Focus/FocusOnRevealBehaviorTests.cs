// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Nvt.Core.Avalonia.Focus;
using Nvt.Core.Avalonia.Threading;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Focus;

/// <summary>Headless characterization of reveal focus and keyboard navigation.</summary>
public sealed class FocusOnRevealBehaviorTests
{
    /// <summary>The attached property is opt-in and rejects null elements.</summary>
    [AvaloniaFact]
    public void AttachedPropertyDefaultsToFalseAndRejectsNull()
    {
        Assert.False(FocusOnRevealBehavior.GetIsEnabled(new Grid()));
        Assert.Equal("element", Assert.Throws<ArgumentNullException>(
            () => FocusOnRevealBehavior.GetIsEnabled(null!)).ParamName);
        Assert.Equal("element", Assert.Throws<ArgumentNullException>(
            () => FocusOnRevealBehavior.SetIsEnabled(null!, true)).ParamName);
        Assert.False(FocusOnRevealBehavior.GetKeepsFocus(new Grid()));
        Assert.Equal("element", Assert.Throws<ArgumentNullException>(
            () => FocusOnRevealBehavior.GetKeepsFocus(null!)).ParamName);
        Assert.Equal("element", Assert.Throws<ArgumentNullException>(
            () => FocusOnRevealBehavior.SetKeepsFocus(null!, true)).ParamName);
    }

    /// <summary>A shown, enabled surface keeps outside reveals from taking focus, even when it opens after queuing.</summary>
    [AvaloniaTheory]
    [InlineData(true, true, false, false)]
    [InlineData(false, true, false, true)]
    [InlineData(true, false, false, true)]
    [InlineData(true, true, true, true)]
    public void ShownSurfaceKeepsOutsideRevealsFromTakingFocus(
        bool surfaceVisible, bool surfaceEnabled, bool revealInside, bool expectedFocus)
    {
        var dispatcher = UiThread.RegisterCurrentDispatcher();
        var other = new Grid { Focusable = true };
        var revealed = new Grid { Focusable = true, IsVisible = false };
        var content = new StackPanel();
        var surface = new Border { Child = content, IsVisible = false, IsEnabled = surfaceEnabled };
        var root = new StackPanel { Children = { other, surface } };
        (revealInside ? content : root).Children.Add(revealed);
        FocusOnRevealBehavior.SetIsEnabled(revealed, true);
        FocusOnRevealBehavior.SetKeepsFocus(surface, true);
        var window = new Window { Content = root };
        try
        {
            window.Show();
            dispatcher.RunJobs();
            Assert.True(other.Focus());

            revealed.IsVisible = true;
            surface.IsVisible = surfaceVisible;
            dispatcher.RunJobs();

            Assert.Same(expectedFocus ? revealed : other, window.FocusManager?.GetFocusedElement());
        }
        finally { window.Close(); }
    }

    /// <summary>Reveal moves focus without a ring; subsequent Tab navigation shows the ring.</summary>
    [AvaloniaFact]
    public void AttachmentQueuesFocusWithoutRingUntilTabNavigation()
    {
        var dispatcher = UiThread.RegisterCurrentDispatcher();
        var target = new Grid { Focusable = true, Height = 20 };
        var next = new Grid { Focusable = true, Height = 20 };
        NavigationMethod? navigation = null;
        target.GotFocus += (_, e) => navigation = e.NavigationMethod;
        FocusOnRevealBehavior.SetIsEnabled(target, true);
        var window = new Window();
        try
        {
            window.Show();
            window.Content = new StackPanel { Children = { target, next } };
            Assert.False(target.IsFocused);
            dispatcher.RunJobs();

            Assert.Same(target, window.FocusManager?.GetFocusedElement());
            Assert.True(target.IsFocused);
            Assert.Equal(NavigationMethod.Unspecified, navigation);
            Assert.DoesNotContain(":focus-visible", target.Classes);

            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            dispatcher.RunJobs();
            Assert.Same(next, window.FocusManager?.GetFocusedElement());
            Assert.Contains(":focus-visible", next.Classes);
        }
        finally { window.Close(); }
    }

    /// <summary>Queued focus uses the target's current availability when the dispatcher runs.</summary>
    [AvaloniaTheory]
    [InlineData(true, true, true, true)]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, false, false)]
    public void QueuedFocusChecksCurrentVisibilityEnabledStateAndFocusability(
        bool visible, bool enabled, bool focusable, bool expectedFocus)
    {
        var dispatcher = UiThread.RegisterCurrentDispatcher();
        var target = new Grid { Focusable = true };
        FocusOnRevealBehavior.SetIsEnabled(target, true);
        var window = new Window();
        try
        {
            window.Show();
            window.Content = target;
            target.IsVisible = visible;
            target.IsEnabled = enabled;
            target.Focusable = focusable;
            dispatcher.RunJobs();
            Assert.Equal(expectedFocus, target.IsFocused);
        }
        finally { window.Close(); }
    }

    /// <summary>Hidden or disabled ancestors prevent an otherwise available child from taking focus.</summary>
    [AvaloniaTheory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void QueuedFocusChecksEffectiveAncestorAvailability(bool visible, bool enabled)
    {
        var dispatcher = UiThread.RegisterCurrentDispatcher();
        var target = new Grid { Focusable = true };
        FocusOnRevealBehavior.SetIsEnabled(target, true);
        var parent = new Border { Child = target, IsVisible = visible, IsEnabled = enabled };
        var window = new Window { Content = parent };
        try
        {
            window.Show();
            dispatcher.RunJobs();
            Assert.False(target.IsFocused);
        }
        finally { window.Close(); }
    }

    /// <summary>Showing the attached target queues focus; changing unrelated properties does not.</summary>
    [AvaloniaFact]
    public void VisibilityRevealQueuesFocus()
    {
        var dispatcher = UiThread.RegisterCurrentDispatcher();
        var target = new Grid { Focusable = true, IsVisible = false };
        var other = new Grid { Focusable = true };
        FocusOnRevealBehavior.SetIsEnabled(target, true);
        var window = new Window { Content = new StackPanel { Children = { other, target } } };
        try
        {
            window.Show();
            dispatcher.RunJobs();
            Assert.True(other.Focus());
            target.IsVisible = true;
            Assert.Same(other, window.FocusManager?.GetFocusedElement());
            dispatcher.RunJobs();
            Assert.Same(target, window.FocusManager?.GetFocusedElement());
            Assert.DoesNotContain(":focus-visible", target.Classes);

            Assert.True(other.Focus());
            target.Width = 100;
            dispatcher.RunJobs();
            Assert.Same(other, window.FocusManager?.GetFocusedElement());
        }
        finally { window.Close(); }
    }

    /// <summary>Enabling an already attached target waits for a reveal; disabling cancels queued focus.</summary>
    [AvaloniaFact]
    public void EnableWaitsForRevealAndDisableCancelsQueuedFocus()
    {
        var dispatcher = UiThread.RegisterCurrentDispatcher();
        var target = new Grid { Focusable = true };
        var other = new Grid { Focusable = true };
        var window = new Window { Content = new StackPanel { Children = { other, target } } };
        try
        {
            window.Show();
            Assert.True(other.Focus());
            FocusOnRevealBehavior.SetIsEnabled(target, true);
            dispatcher.RunJobs();
            Assert.Same(other, window.FocusManager?.GetFocusedElement());

            target.IsVisible = false;
            target.IsVisible = true;
            FocusOnRevealBehavior.SetIsEnabled(target, false);
            dispatcher.RunJobs();
            Assert.Same(other, window.FocusManager?.GetFocusedElement());
            target.IsVisible = false;
            target.IsVisible = true;
            dispatcher.RunJobs();
            Assert.Same(other, window.FocusManager?.GetFocusedElement());

            FocusOnRevealBehavior.SetIsEnabled(target, true);
            target.IsVisible = false;
            target.IsVisible = true;
            dispatcher.RunJobs();
            Assert.Same(target, window.FocusManager?.GetFocusedElement());
        }
        finally { window.Close(); }
    }

    /// <summary>An ancestor-only reveal does not queue focus, while reattachment does.</summary>
    [AvaloniaFact]
    public void AncestorRevealWaitsForTargetReattachment()
    {
        var dispatcher = UiThread.RegisterCurrentDispatcher();
        var target = new Grid { Focusable = true };
        var other = new Grid { Focusable = true };
        var parent = new Border { Child = target, IsVisible = false };
        FocusOnRevealBehavior.SetIsEnabled(target, true);
        var window = new Window { Content = new StackPanel { Children = { other, parent } } };
        try
        {
            window.Show();
            dispatcher.RunJobs();
            Assert.True(other.Focus());
            parent.IsVisible = true;
            dispatcher.RunJobs();
            Assert.Same(other, window.FocusManager?.GetFocusedElement());

            parent.Child = null;
            parent.Child = target;
            dispatcher.RunJobs();
            Assert.Same(target, window.FocusManager?.GetFocusedElement());
        }
        finally { window.Close(); }
    }
}
