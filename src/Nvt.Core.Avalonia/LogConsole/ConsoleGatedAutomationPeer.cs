// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;

namespace Nvt.Core.Avalonia.LogConsole;

/// <summary>A console automation peer that reports neutral values while its owner is unavailable.</summary>
internal abstract class ConsoleGatedAutomationPeer(Control owner) : ControlAutomationPeer(owner)
{
    // Each peer decides when its owner can serve reads, for example after disposal or detach.
    private protected abstract bool IsAvailable { get; }

    // UI-thread reads expose neutral values after disposal or detach.
    protected override string GetAcceleratorKeyCore() => IsAvailable ? (base.GetAcceleratorKeyCore() ?? string.Empty) : string.Empty;
    protected override string GetAccessKeyCore() => IsAvailable ? (base.GetAccessKeyCore() ?? string.Empty) : string.Empty;
    protected override string GetAutomationIdCore() => IsAvailable ? (base.GetAutomationIdCore() ?? string.Empty) : string.Empty;
    protected override Rect GetBoundingRectangleCore() => IsAvailable ? base.GetBoundingRectangleCore() : default;
    protected override string GetClassNameCore() => IsAvailable ? Owner.GetType().Name : string.Empty;
    protected override string GetHelpTextCore() => IsAvailable ? (base.GetHelpTextCore() ?? string.Empty) : string.Empty;
    protected override string GetPlaceholderTextCore() => string.Empty;
    protected override string GetItemTypeCore() => string.Empty;
    protected override string GetItemStatusCore() => string.Empty;
    protected override string GetLocalizedControlTypeCore() => IsAvailable ? base.GetLocalizedControlTypeCore() : string.Empty;
    protected override AutomationPeer? GetLabeledByCore() => IsAvailable ? base.GetLabeledByCore() : null;
    protected override AutomationLandmarkType? GetLandmarkTypeCore() => IsAvailable ? base.GetLandmarkTypeCore() : null;
    protected override int GetHeadingLevelCore() => IsAvailable ? base.GetHeadingLevelCore() : 0;
    protected override AutomationPeer? GetParentCore() => IsAvailable ? base.GetParentCore() : null;
    protected override bool HasKeyboardFocusCore() => IsAvailable && base.HasKeyboardFocusCore();
    protected override bool IsContentElementCore() => IsAvailable;
    protected override bool IsControlElementCore() => IsAvailable;
    protected override bool IsEnabledCore() => IsAvailable && base.IsEnabledCore();
    protected override bool IsKeyboardFocusableCore() => IsAvailable && base.IsKeyboardFocusableCore();
    protected override bool IsOffscreenCore() => !IsAvailable || base.IsOffscreenCore();
    protected override void SetFocusCore() { if (IsAvailable) base.SetFocusCore(); }
    protected override void BringIntoViewCore() { if (IsAvailable) base.BringIntoViewCore(); }
    protected override bool ShowContextMenuCore() => IsAvailable && base.ShowContextMenuCore();
}
