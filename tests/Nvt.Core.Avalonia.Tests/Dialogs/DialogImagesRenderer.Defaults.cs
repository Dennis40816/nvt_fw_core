// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Nvt.Core.Avalonia.Dialogs;
using Nvt.Core.Avalonia.Tests.ListMenu;
using Nvt.Core.Hosting;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Dialogs;

/// <summary>Writes actual dialog frames only when NVT_DIALOG_IMAGES_DIR names an output folder.</summary>
public sealed partial class DialogImagesRenderer
{
    // This file and DialogTestHost.cs use only APIs of the branch base, so both can be copied there.
    /// <summary>Renders unconfigured dialogs using only APIs available at the branch base.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RenderDefaultOptions(bool dark)
    {
        string? destination = HostEnvironment.GetVariable("NVT_DIALOG_IMAGES_DIR");
        if (string.IsNullOrWhiteSpace(destination)) return;
        Render(destination, "confirm-default", dark,
            () => new ConfirmDialog("Confirm change", "Continue with this change?", "Continue", "Cancel"));
        Render(destination, "warning-default", dark,
            () => new WarningDialog("Check this change", "Review the project before continuing."));
    }

    private static void Render(string destination, string name, bool dark, Func<Window> create,
        Action<Window>? prepare = null)
    {
        using var host = new DialogTestHost<Window>(create);
        Window dialog = host.Dialog;
        dialog.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        ListMenuTestHost.Include(dialog, "ScrollStyles");
        dialog.Show();
        ListMenuTestHost.Flush(dialog);
        prepare?.Invoke(dialog);
        ListMenuTestHost.Flush(dialog);
        Assert.Equal(1, dialog.RenderScaling);
        using var frame = dialog.CaptureRenderedFrame();
        Assert.NotNull(frame);
        Assert.Equal((int)dialog.ClientSize.Width, frame.PixelSize.Width);
        Assert.Equal((int)dialog.ClientSize.Height, frame.PixelSize.Height);
        Directory.CreateDirectory(destination);
        string file = System.IO.Path.Combine(destination, $"{name}-{(dark ? "dark" : "light")}.png");
        frame.Save(file, PngBitmapEncoderOptions.Default);
    }
}
