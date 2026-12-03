// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;

namespace Nvt.Core.Avalonia.Dialogs;

/// <summary>Sizes a <see cref="ConfirmDialog"/> that shows more than a message and two buttons.</summary>
internal static class ConfirmDialogLayout
{
    private const double DetailedWidth = 420;
    private const double DetailedMaxHeight = 480;

    /// <summary>Widens the window and lets its height follow the content, up to a limit where the body scrolls.</summary>
    internal static void FitDetails(Window window)
    {
        window.Width = DetailedWidth;
        window.Height = double.NaN;
        window.MaxHeight = DetailedMaxHeight;
        window.SizeToContent = SizeToContent.Height;
    }
}
