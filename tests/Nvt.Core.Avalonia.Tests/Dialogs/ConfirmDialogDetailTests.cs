// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Nvt.Core.Avalonia.Dialogs;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Dialogs;

/// <summary>The optional consequence text and next-start warning of the confirmation.</summary>
public sealed class ConfirmDialogDetailTests
{
    /// <summary>A dialog without the options, or with blank values, keeps its fixed size and positions.</summary>
    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void BlankDetailsKeepTheFixedLayout(string? blank)
    {
        using var host = new DialogTestHost<ConfirmDialog>(() => new ConfirmDialog("Confirm", "Proceed?", "Yes", "No")
        {
            ConsequenceText = blank,
            NextStartMessage = blank,
        });
        ConfirmDialog dialog = host.Dialog;
        dialog.Show();
        host.RunJobs();

        Assert.Equal(new Size(360, 170), dialog.ClientSize);
        Assert.Equal(SizeToContent.Manual, dialog.SizeToContent);
        Assert.Equal(double.PositiveInfinity, dialog.MaxHeight);
        Assert.False(dialog.FindControl<Control>("ConsequencesText")!.IsEffectivelyVisible);
        Assert.False(dialog.FindControl<Control>("NextStartSection")!.IsEffectivelyVisible);
        Rect message = host.BoundsOf("MessageText");
        Assert.Equal(16, message.Left);
        Assert.Equal(host.BoundsOf("TitleText").Bottom + 8, message.Top);
        Assert.Equal(328, message.Width);
        Assert.Equal(new Point(344, 154), host.BoundsOf("ConfirmButton").BottomRight);
        Assert.Equal(host.BoundsOf("ConfirmButton").Left - 8, host.BoundsOf("CancelButton").Right);
    }

    /// <summary>Each supplied detail appears below the message in a wider window that fits it.</summary>
    [AvaloniaTheory]
    [InlineData("This removes the edits.", null)]
    [InlineData(null, "The next start uses the new settings.")]
    [InlineData("This removes the edits.", "The next start uses the new settings.")]
    public void SuppliedDetailsAppearInAFittedWindow(string? consequence, string? nextStart)
    {
        using var host = new DialogTestHost<ConfirmDialog>(() => new ConfirmDialog("Confirm", "Proceed?", "Yes", "No")
        {
            ConsequenceText = consequence,
            NextStartMessage = nextStart,
        });
        ConfirmDialog dialog = host.Dialog;
        dialog.Show();
        host.RunJobs();

        Assert.Equal(consequence, dialog.ConsequenceText);
        Assert.Equal(nextStart, dialog.NextStartMessage);
        Assert.Equal(440, dialog.ClientSize.Width);
        Assert.InRange(dialog.ClientSize.Height, 100, 480);
        ScrollViewer scroll = dialog.FindControl<ScrollViewer>("MessageScroll")!;
        Assert.True(scroll.Extent.Height <= scroll.Viewport.Height);
        Assert.Equal(consequence is not null, dialog.FindControl<Control>("ConsequencesText")!.IsEffectivelyVisible);
        Assert.Equal(nextStart is not null, dialog.FindControl<Control>("NextStartSection")!.IsEffectivelyVisible);
        if (consequence is not null) Assert.True(host.BoundsOf("MessageText").Bottom < host.BoundsOf("ConsequencesText").Top);
        if (nextStart is not null) Assert.True(host.BoundsOf("MessageText").Bottom < host.BoundsOf("NextStartSection").Top);
        Assert.Equal(dialog.ClientSize.Height - 16, host.BoundsOf("ConfirmButton").Bottom);
    }

    /// <summary>A long consequence stops the window at its height limit and scrolls above the buttons.</summary>
    [AvaloniaFact]
    public void LongConsequenceScrollsInTheLimitedWindow()
    {
        using var host = new DialogTestHost<ConfirmDialog>(() => new ConfirmDialog("Confirm", "Proceed?", "Yes", "No")
        {
            ConsequenceText = string.Join('\n', Enumerable.Repeat("This removes the edits.", 60)),
        });
        ConfirmDialog dialog = host.Dialog;
        dialog.Show();
        host.RunJobs();

        Assert.Equal(480, dialog.ClientSize.Height);
        ScrollViewer scroll = dialog.FindControl<ScrollViewer>("MessageScroll")!;
        Assert.True(scroll.Extent.Height > scroll.Viewport.Height);
        Assert.True(host.BoundsOf("MessageScroll").Bottom <= host.BoundsOf("ConfirmButton").Top);
        Assert.Equal(464, host.BoundsOf("ConfirmButton").Bottom);
    }
}
