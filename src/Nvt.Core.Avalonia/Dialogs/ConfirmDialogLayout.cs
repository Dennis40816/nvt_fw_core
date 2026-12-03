// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Input;

namespace Nvt.Core.Avalonia.Dialogs;

/// <summary>Places the buttons of a <see cref="ConfirmDialog"/> and sizes one that shows optional content.</summary>
internal static class ConfirmDialogLayout
{
    private const double DetailedWidth = 440;
    private const double DetailedMaxHeight = 480;

    /// <summary>
    /// Puts the default button rightmost. A shown dismiss button joins the right group, and a Cancel button
    /// that is not the default then takes the left edge, away from the other two.
    /// </summary>
    internal static void ArrangeActions(Panel leading, Panel actions, Button confirm, Button cancel, Button dismiss)
    {
        var focused = TopLevel.GetTopLevel(confirm)?.FocusManager?.GetFocusedElement() as Control;
        bool restoreFocus = confirm.IsKeyboardFocusWithin || cancel.IsKeyboardFocusWithin || dismiss.IsKeyboardFocusWithin;
        bool focusVisible = focused?.Classes.Contains(":focus-visible") == true;
        Button[] ordered = cancel.IsDefault ? [confirm, cancel] : [cancel, confirm];
        Button[] left = [dismiss];
        Button[] right = ordered;
        if (dismiss.IsVisible)
        {
            left = cancel.IsDefault ? [] : [cancel];
            right = cancel.IsDefault ? [dismiss, .. ordered] : [dismiss, confirm];
        }

        // A button leaves its old panel before the other panel takes it.
        RemoveOthers(leading, left);
        RemoveOthers(actions, right);
        Place(leading, left);
        Place(actions, right);
        leading.IsVisible = dismiss.IsVisible && left.Length > 0;
        if (restoreFocus && focused is { IsFocused: false })
            focused.Focus(focusVisible ? NavigationMethod.Tab : NavigationMethod.Unspecified);
    }

    private static void RemoveOthers(Panel panel, Button[] wanted) =>
        panel.Children.RemoveAll(panel.Children.Except(wanted).ToArray());

    private static void Place(Panel panel, Button[] wanted)
    {
        for (int index = 0; index < wanted.Length; index++)
        {
            int current = panel.Children.IndexOf(wanted[index]);
            if (current < 0) panel.Children.Insert(index, wanted[index]);
            else if (current != index) panel.Children.Move(current, index);
        }
    }

    /// <summary>Widens the window and lets its height follow the content, up to a limit where the body scrolls.</summary>
    internal static void FitDetails(Window window)
    {
        window.Width = DetailedWidth;
        window.Height = double.NaN;
        window.MaxHeight = DetailedMaxHeight;
        window.SizeToContent = SizeToContent.Height;
    }
}
