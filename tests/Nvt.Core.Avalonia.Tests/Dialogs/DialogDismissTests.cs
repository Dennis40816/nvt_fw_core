// Copyright (c) 2026 Dennis Liu. All rights reserved.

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

    private static ConfirmDialog CreateWithDismiss() =>
        new("Unsaved project", "Save the project before loading another one?", "Save and load", "Load without saving",
            emphasizeCancel: true)
        {
            DismissText = "Cancel",
            DismissTip = "Keep the project open.",
        };
}
