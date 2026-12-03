// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Themes.Fluent;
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
        var fluent = new FluentTheme();
        Application.Current!.Styles.Add(fluent);
        Window dialog = warning ? new WarningDialog("Warning", message) : new ConfirmDialog("Confirm", message, "Yes", "No");
        try
        {
            dialog.Show();
            UiTestDispatcher.Capture(dialog).RunJobs();
            ScrollViewer scroll = dialog.FindControl<ScrollViewer>("MessageScroll")!;
            Control title = dialog.FindControl<Control>("TitleText")!;
            Control button = dialog.FindControl<Control>(warning ? "OkButton" : "ConfirmButton")!;
            Assert.Equal(ScrollBarVisibility.Disabled, scroll.HorizontalScrollBarVisibility);
            Assert.Equal(lines > 1, scroll.Extent.Height > scroll.Viewport.Height);
            Rect titleBounds = BoundsIn(title);
            Rect buttonBounds = BoundsIn(button);
            Assert.True(titleBounds.Bottom <= BoundsIn(scroll).Top);
            Assert.True(BoundsIn(scroll).Bottom <= buttonBounds.Top);
            Assert.True(buttonBounds.Bottom <= dialog.ClientSize.Height);

            scroll.Offset = new Vector(0, scroll.Extent.Height);
            UiTestDispatcher.Capture(dialog).RunJobs();

            Assert.Equal(lines > 1, scroll.Offset.Y > 0);
            Assert.Equal(titleBounds, BoundsIn(title));
            Assert.Equal(buttonBounds, BoundsIn(button));
        }
        finally
        {
            dialog.Close();
            Application.Current.Styles.Remove(fluent);
        }

        Rect BoundsIn(Control control) => new(control.TranslatePoint(default, dialog)!.Value, control.Bounds.Size);
    }
}
