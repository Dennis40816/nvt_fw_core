// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Nvt.Core.Avalonia.Dialogs;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Dialogs;

/// <summary>The optional dismiss button of the confirmation, and Escape in both dialogs.</summary>
public sealed class DialogDismissTests
{
    /// <summary>The dismiss button, Escape and closing give no result; the other two buttons keep theirs.</summary>
    [AvaloniaTheory]
    [InlineData("ConfirmButton", true)]
    [InlineData("CancelButton", false)]
    [InlineData("DismissButton", null)]
    [InlineData("Escape", null)]
    [InlineData("Close", null)]
    [InlineData("Enter", true)]
    [InlineData("FocusedDismissEnter", null)]
    public async Task DismissalIsDistinctFromCancel(string action, bool? expected)
    {
        using var host = new DialogTestHost<ConfirmDialog>(CreateWithDismiss);
        ConfirmDialog dialog = host.Dialog;
        var owner = new Window();
        try
        {
            owner.Show();
            Task<bool?> result = dialog.ShowDialog<bool?>(owner);
            host.RunJobs();
            Button dismiss = dialog.FindControl<Button>("DismissButton")!;
            Assert.False(result.IsCompleted);
            switch (action)
            {
                case "Close":
                    dialog.Close();
                    break;
                case "Escape":
                    dialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                    break;
                case "Enter":
                    dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                    break;
                case "FocusedDismissEnter":
                    Assert.True(dismiss.Focus(NavigationMethod.Tab));
                    dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                    break;
                default:
                    dialog.FindControl<Button>(action)!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    break;
            }

            Assert.True(result.IsCompleted);
            Assert.Equal(expected, await result);
        }
        finally { owner.Close(); }
    }

    /// <summary>Cancel keeps to the left of the other two, unless it is the default; Tab follows the screen order.</summary>
    [AvaloniaTheory]
    [InlineData(ConfirmDialogButton.Confirm, "CancelButton", "DismissButton", "ConfirmButton")]
    [InlineData(ConfirmDialogButton.Cancel, "DismissButton", "ConfirmButton", "CancelButton")]
    public void FooterOrdersThreeButtons(ConfirmDialogButton defaultButton, string first, string second, string third)
    {
        using var host = new DialogTestHost<ConfirmDialog>(CreateWithDismiss);
        ConfirmDialog dialog = host.Dialog;
        dialog.DefaultButton = defaultButton;
        dialog.Show();
        host.RunJobs();

        Assert.Equal(440, dialog.ClientSize.Width);
        Assert.Equal("Cancel", dialog.DismissText);
        Assert.Equal("Keep the project open.", dialog.DismissTip);
        Assert.Equal("Keep the project open.", ToolTip.GetTip(dialog.FindControl<Button>("DismissButton")!));
        double gap = host.BoundsOf(second).Left - host.BoundsOf(first).Right;
        if (defaultButton == ConfirmDialogButton.Confirm)
        {
            Assert.Equal(16, host.BoundsOf(first).Left, 0.5);
            Assert.True(gap > 8);
        }
        else
        {
            Assert.Equal(8, gap, 0.5);
        }

        Assert.Equal(host.BoundsOf(second).Right + 8, host.BoundsOf(third).Left, 0.5);
        Assert.Equal(424, host.BoundsOf(third).Right, 0.5);

        Assert.True(dialog.FindControl<Button>(first)!.Focus(NavigationMethod.Tab));
        string[] order = [first, second, third];
        var visited = new List<string> { first };
        // A button label is selectable text, so it takes a Tab stop of its own.
        for (int press = 0; press < 4; press++)
        {
            dialog.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            string? name = order.FirstOrDefault(item => dialog.FindControl<Button>(item)!.IsKeyboardFocusWithin);
            if (name is not null && !visited.Contains(name)) visited.Add(name);
        }

        Assert.Equal(order, visited);
    }

    /// <summary>Without a dismiss text the confirmation keeps two buttons, its size, and ignores Escape.</summary>
    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void BlankDismissTextChangesNothing(string? blank)
    {
        using var host = new DialogTestHost<ConfirmDialog>(() =>
            new ConfirmDialog("Confirm", "Proceed?", "Yes", "No") { DismissText = blank });
        ConfirmDialog dialog = host.Dialog;
        dialog.Show();
        host.RunJobs();

        Assert.Equal(360, dialog.ClientSize.Width);
        Assert.Equal(170, dialog.ClientSize.Height);
        Assert.False(dialog.FindControl<Button>("DismissButton")!.IsEffectivelyVisible);
        Assert.Equal(host.BoundsOf("ConfirmButton").Left - 8, host.BoundsOf("CancelButton").Right);
        dialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        host.RunJobs();
        Assert.True(dialog.IsVisible);
    }

    /// <summary>Escape closes the warning only when the application asks for it.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void WarningEscapeIsOptional(bool closeOnEscape)
    {
        using var host = new DialogTestHost<WarningDialog>(() => new WarningDialog("Warning", "Check this."));
        WarningDialog dialog = host.Dialog;
        Assert.False(dialog.CloseOnEscape);
        dialog.CloseOnEscape = closeOnEscape;
        dialog.Show();
        host.RunJobs();

        Assert.Equal(closeOnEscape, dialog.CloseOnEscape);
        dialog.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        host.RunJobs();
        Assert.Equal(!closeOnEscape, dialog.IsVisible);
    }

    /// <summary>Changing the default after tabbing to Cancel keeps its focus ring and Enter result.</summary>
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChangingDefaultPreservesCancelFocus(bool keyboard)
    {
        using var host = new DialogTestHost<ConfirmDialog>(CreateWithDismiss);
        ConfirmDialog dialog = host.Dialog;
        dialog.DefaultButton = ConfirmDialogButton.Cancel;
        var owner = new Window();
        try
        {
            owner.Show();
            Task<bool?> result = dialog.ShowDialog<bool?>(owner);
            host.RunJobs();
            Button cancel = dialog.FindControl<Button>("CancelButton")!;
            if (keyboard)
            {
                for (int press = 0; press < 12 && !cancel.IsFocused; press++)
                    dialog.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            }
            else Assert.True(cancel.Focus(NavigationMethod.Pointer));
            Assert.True(cancel.IsFocused);
            Assert.Equal(keyboard, cancel.Classes.Contains(":focus-visible"));

            dialog.DefaultButton = ConfirmDialogButton.Confirm;
            host.RunJobs();

            Assert.True(cancel.IsFocused);
            Assert.Equal(keyboard, cancel.Classes.Contains(":focus-visible"));
            dialog.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            Assert.True(result.IsCompleted);
            Assert.False(await result);
        }
        finally { owner.Close(); }
    }

    /// <summary>Buttons with long labels take fully visible rows and leave room for the message.</summary>
    [AvaloniaTheory]
    [InlineData(ConfirmDialogButton.Cancel, true)]
    [InlineData(ConfirmDialogButton.Confirm, true)]
    [InlineData(ConfirmDialogButton.Cancel, false)]
    [InlineData(ConfirmDialogButton.Confirm, false)]
    public void LongButtonsStayInsideTheWindow(ConfirmDialogButton defaultButton, bool dismiss)
    {
        using var host = new DialogTestHost<ConfirmDialog>(() => new ConfirmDialog("Unsaved project",
            "Save the project before loading another one?", "Save and load the selected project",
            "Load the selected project without saving")
        {
            DismissText = dismiss ? "Continue editing this project" : null,
            DefaultButton = defaultButton,
        });
        ConfirmDialog dialog = host.Dialog;
        dialog.Show();
        host.RunJobs();

        Rect window = new(default(Point), dialog.ClientSize);
        string[] names = dismiss ? ["ConfirmButton", "CancelButton", "DismissButton"] : ["ConfirmButton", "CancelButton"];
        foreach (string name in names)
        {
            Button button = dialog.FindControl<Button>(name)!;
            Rect bounds = host.BoundsOf(name);
            Assert.True(button.IsEffectivelyVisible);
            Assert.True(window.Contains(bounds), $"{name}: {bounds} outside {window}");
            button.Measure(Size.Infinity);
            Assert.True(bounds.Width >= button.DesiredSize.Width, $"{name}: clipped label");
        }
        Assert.True(names.Select(name => host.BoundsOf(name).Top).Distinct().Count() > 1);
        Rect message = host.BoundsOf("MessageScroll");
        Assert.True(message.Height > 0);
        Assert.True(message.Bottom <= names.Min(name => host.BoundsOf(name).Top));
        if (!dismiss) Assert.Equal(new Size(360, 170), dialog.ClientSize);
    }

    private static ConfirmDialog CreateWithDismiss() =>
        new("Unsaved project", "Save the project before loading another one?", "Save and load", "Load without saving",
            emphasizeCancel: true)
        {
            DismissText = "Cancel",
            DismissTip = "Keep the project open.",
        };
}
