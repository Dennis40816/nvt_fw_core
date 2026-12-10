// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Nvt.Core.Avalonia.LogConsole;
using Xunit;
using static Nvt.Core.Avalonia.Tests.LogConsole.ConsoleAccessibilitySupport;

namespace Nvt.Core.Avalonia.Tests.LogConsole;

public sealed class ConsoleAutomationPeerTests
{
    [Fact]
    public void ListAndRowShareInternalAutomationOwner()
    {
        var owner = typeof(ConsoleAutomationPeer);
        Assert.True(owner.IsNotPublic);
        Assert.True(owner.IsAbstract);
        Assert.Equal(typeof(ControlAutomationPeer), owner.BaseType);
        Assert.Equal(owner, typeof(ConsoleListAutomationPeer).BaseType);
        Assert.Equal(owner, typeof(ConsoleRowAutomationPeer).BaseType);
    }

    [AvaloniaFact]
    public void ConstructionDoesNotReadAvailability()
    {
        var owner = new Control();
        var peer = new ConstructionPeer(owner);
        Assert.Same(owner, peer.Owner);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AvailableMetadataDelegatesToAvalonia(bool row)
    {
        using var scene = new ConsoleInteractionScene();
        var peer = Target(scene, row);
        var owner = peer.Owner;
        ConfigureMetadata(owner, scene.Window);
        var reference = new AvaloniaPeer(owner, peer.GetAutomationControlType());

        AssertDelegatedMetadata(reference, peer);
        Assert.Equal(owner.GetType().Name, peer.GetClassName());
        Assert.Equal(string.Empty, peer.GetPlaceholderText());
        Assert.Equal(string.Empty, peer.GetItemType());
        Assert.Equal(string.Empty, peer.GetItemStatus());
        Assert.True(peer.IsContentElement());
        Assert.True(peer.IsControlElement());
        var parent = row ? List(scene.View)
            : ControlAutomationPeer.CreatePeerForElement(Assert.IsAssignableFrom<Control>(scene.View.GetVisualParent()));
        Assert.Same(parent, peer.GetParent());
        owner.IsEnabled = false;
        Assert.False(peer.IsEnabled());
        Assert.Equal(reference.IsEnabled(), peer.IsEnabled());
        owner.Focusable = false;
        Assert.False(peer.IsKeyboardFocusable());
        Assert.Equal(reference.IsKeyboardFocusable(), peer.IsKeyboardFocusable());
        owner.IsVisible = false;
        Assert.True(peer.IsOffscreen());
        Assert.Equal(reference.IsOffscreen(), peer.IsOffscreen());
    }

    private static void AssertDelegatedMetadata(AutomationPeer reference, AutomationPeer peer)
    {
        Assert.Equal(reference.GetAcceleratorKey(), peer.GetAcceleratorKey());
        Assert.Equal(reference.GetAccessKey(), peer.GetAccessKey());
        Assert.Equal(reference.GetAutomationId(), peer.GetAutomationId());
        Assert.Equal(reference.GetBoundingRectangle(), peer.GetBoundingRectangle());
        Assert.Equal(reference.GetHelpText(), peer.GetHelpText());
        Assert.Equal(reference.GetLocalizedControlType(), peer.GetLocalizedControlType());
        Assert.Same(reference.GetLabeledBy(), peer.GetLabeledBy());
        Assert.Equal(reference.GetLandmarkType(), peer.GetLandmarkType());
        Assert.Equal(reference.GetHeadingLevel(), peer.GetHeadingLevel());
        Assert.Equal(reference.HasKeyboardFocus(), peer.HasKeyboardFocus());
        Assert.Equal(reference.IsEnabled(), peer.IsEnabled());
        Assert.Equal(reference.IsKeyboardFocusable(), peer.IsKeyboardFocusable());
        Assert.Equal(reference.IsOffscreen(), peer.IsOffscreen());
    }

    [AvaloniaTheory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public void UnavailableMetadataIsNeutral(bool row, int lifecycle)
    {
        using var scene = new ConsoleInteractionScene();
        var peer = Target(scene, row);
        ConfigureMetadata(peer.Owner, scene.Window);
        Assert.Equal("console-peer", peer.GetAutomationId());
        Assert.True(peer.IsEnabled());

        MakeUnavailable(scene, lifecycle);

        AssertNeutral(peer);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AvailableInteractionsDelegateToAvalonia(bool row)
    {
        using var scene = new ConsoleInteractionScene(composed: true);
        var peer = Target(scene, row);
        var reference = new AvaloniaPeer(peer.Owner, peer.GetAutomationControlType());
        var next = new Button { Content = "Next" };
        Assert.IsType<Grid>(scene.Window.Content).Children.Add(next);
        ConsoleInteractionWindow.Pump(scene.Window);
        next.Focus();
        reference.SetFocus();
        var expectedFocus = scene.Window.FocusManager!.GetFocusedElement();
        Assert.NotSame(next, expectedFocus);
        next.Focus();
        peer.SetFocus();
        Assert.Same(expectedFocus, scene.Window.FocusManager.GetFocusedElement());
        Assert.Equal(reference.HasKeyboardFocus(), peer.HasKeyboardFocus());
        var brings = 0;
        peer.Owner.AddHandler(Control.RequestBringIntoViewEvent, (_, _) => brings++);
        reference.BringIntoView();
        var expectedBrings = brings;
        Assert.True(expectedBrings > 0);
        brings = 0;
        peer.BringIntoView();
        Assert.Equal(expectedBrings, brings);
        using var menu = new MenuScope(peer.Owner);
        Assert.True(reference.ShowContextMenu());
        Assert.True(menu.Menu.IsOpen);
        menu.Menu.Close();
        Assert.True(peer.ShowContextMenu());
        Assert.True(menu.Menu.IsOpen);
    }

    [AvaloniaTheory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(true, 2)]
    public void UnavailableInteractionsHaveNoSideEffects(bool row, int lifecycle)
    {
        using var scene = new ConsoleInteractionScene(composed: true);
        var peer = Target(scene, row);
        using var menu = new MenuScope(peer.Owner);
        MakeUnavailable(scene, lifecycle);
        scene.Header!.FindControl<Button>("Display")!.Focus(NavigationMethod.Tab);
        var focused = scene.Window.FocusManager!.GetFocusedElement();
        var state = scene.View.ViewState;
        var offset = scene.View.ItemsHost?.Offset;
        var focusEvents = 0;
        var brings = 0;
        var menus = 0;
        var requests = 0;
        peer.Owner.GotFocus += (_, _) => focusEvents++;
        peer.Owner.AddHandler(Control.RequestBringIntoViewEvent, (_, _) => brings++);
        menu.Menu.Opened += (_, _) => menus++;
        scene.View.ViewStateRequested += (_, _) => requests++;

        peer.SetFocus();
        peer.BringIntoView();
        Assert.False(peer.ShowContextMenu());
        ConsoleInteractionWindow.Pump(scene.Window);

        Assert.Equal(0, focusEvents);
        Assert.Equal(0, brings);
        Assert.Equal(0, menus);
        Assert.Equal(0, requests);
        Assert.False(menu.Menu.IsOpen);
        Assert.Same(focused, scene.Window.FocusManager.GetFocusedElement());
        Assert.Same(state, scene.View.ViewState);
        Assert.Equal(offset, scene.View.ItemsHost?.Offset);
        Assert.Empty(scene.Adapters.Copied);
        Assert.Empty(scene.Adapters.Opened);
    }

    private static ControlAutomationPeer Target(ConsoleInteractionScene scene, bool row)
        => row ? Peer(scene.Row(1)) : List(scene.View);

    private static void MakeUnavailable(ConsoleInteractionScene scene, int lifecycle)
    {
        switch (lifecycle)
        {
            case 0: scene.Controller.Dispose(); break;
            case 1: scene.Detach(); break;
            case 2: scene.Row(1).Release(); break;
        }
    }

    private sealed class ConstructionPeer(Control owner) : ConsoleAutomationPeer(owner)
    {
        protected override bool IsAvailable => throw new InvalidOperationException("Availability read during construction");
    }

    private sealed class AvaloniaPeer(Control owner, AutomationControlType controlType) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => controlType;
    }

    private sealed class MenuScope : IDisposable
    {
        private readonly Control _owner;
        internal ContextMenu Menu { get; } = new() { ItemsSource = new[] { "Action" } };
        internal MenuScope(Control owner)
        {
            _owner = owner;
            owner.ContextMenu = Menu;
        }
        public void Dispose()
        {
            Menu.Close();
            _owner.ContextMenu = null;
        }
    }
}
