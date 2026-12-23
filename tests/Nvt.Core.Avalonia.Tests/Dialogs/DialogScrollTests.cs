// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Nvt.Core.Avalonia.Dialogs;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Dialogs;

/// <summary>Long messages scroll between a fixed title and fixed buttons.</summary>
public sealed class DialogScrollTests
{
    /// <summary>A message that does not fit scrolls; the title and the button do not move.</summary>
    [AvaloniaTheory]
    [InlineData(false, 60)]
    [InlineData(true, 60)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    public void OnlyALongMessageScrolls(bool warning, int lines)
    {
        string message = string.Join('\n', Enumerable.Repeat("Review this change.", lines));
        using var host = new DialogTestHost<Window>(() =>
            warning ? new WarningDialog("Warning", message) : new ConfirmDialog("Confirm", message, "Yes", "No"));
        Window dialog = host.Dialog;
        dialog.Show();
        host.RunJobs();
        ScrollViewer scroll = dialog.FindControl<ScrollViewer>("MessageScroll")!;
        string button = warning ? "OkButton" : "ConfirmButton";
        Assert.Equal(ScrollBarVisibility.Disabled, scroll.HorizontalScrollBarVisibility);
        Assert.Equal(lines > 1, scroll.Extent.Height > scroll.Viewport.Height);
        Rect titleBounds = host.BoundsOf("TitleText");
        Rect buttonBounds = host.BoundsOf(button);
        Assert.True(titleBounds.Bottom <= host.BoundsOf("MessageScroll").Top);
        Assert.True(host.BoundsOf("MessageScroll").Bottom <= buttonBounds.Top);
        Assert.True(buttonBounds.Bottom <= dialog.ClientSize.Height);

        scroll.Offset = new Vector(0, scroll.Extent.Height);
        host.RunJobs();

        Assert.Equal(lines > 1, scroll.Offset.Y > 0);
        // The viewport clips the message, so scrolled text stays 8 px or more below the title.
        Assert.True(host.BoundsOf("MessageScroll").Top >= titleBounds.Bottom + 8);
        Assert.Equal(titleBounds, host.BoundsOf("TitleText"));
        Assert.Equal(buttonBounds, host.BoundsOf(button));
    }
}
