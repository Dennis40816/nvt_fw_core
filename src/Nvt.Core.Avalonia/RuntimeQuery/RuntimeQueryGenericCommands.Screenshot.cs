// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Nvt.Core.RuntimeQuery;

namespace Nvt.Core.Avalonia.RuntimeQuery;

public static partial class RuntimeQueryGenericCommands
{
    private static async Task<RuntimeQueryResponseEnvelope> ScreenshotAsync(
        RuntimeQueryGenericCommandOptions options, IReadOnlyDictionary<string, string>? args, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (args is null || !args.TryGetValue("path", out string? path) || string.IsNullOrWhiteSpace(path) ||
            !Path.IsPathFullyQualified(path) || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            return InvalidScreenshotPath();
        }

        try
        {
            path = Path.GetFullPath(path);
        }
        catch (ArgumentException)
        {
            return InvalidScreenshotPath();
        }

        RuntimeQueryScreenshotResult result;
        if (await Task.Run(() => CheckDestination(path), cancellationToken) is { } failure)
        {
            result = failure;
        }
        else if (options.CaptureScreenshot is { } capture)
        {
            cancellationToken.ThrowIfCancellationRequested();
            result = await capture(path, cancellationToken);
        }
        else if (options.GetMainWindow() is { } window)
        {
            // Without the token: the work always starts, so it always releases the bitmap, and it checks the token itself.
            result = await Task.Run(CaptureWindow(window, path, cancellationToken), CancellationToken.None);
        }
        else
        {
            return NoMainWindow();
        }

        return result.Error is { } error
            ? new RuntimeQueryResponseEnvelope(false, null, error)
            : RuntimeQueryResponseEnvelope.Success(new
            {
                path,
                pixelWidth = result.PixelWidth,
                pixelHeight = result.PixelHeight,
                fileSize = result.FileSize
            });
    }

    private static RuntimeQueryScreenshotResult? CheckDestination(string path)
    {
        return File.Exists(path) || Directory.Exists(path) ? ScreenshotFileExists()
            : Directory.Exists(Path.GetDirectoryName(path)) ? null
            : RuntimeQueryScreenshotResult.Failure(
                RuntimeQueryGenericFailureCodes.InvalidArguments, "The folder for '--path' does not exist.");
    }

    // Renders on the UI thread and returns the encode and publish work for a worker.
    private static Func<RuntimeQueryScreenshotResult> CaptureWindow(Window window, string path,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        window.UpdateLayout();
        if (window.WindowState == WindowState.Minimized || window.Bounds.Width <= 0 || window.Bounds.Height <= 0)
        {
            return () => RuntimeQueryScreenshotResult.Failure(
                RuntimeQueryGenericFailureCodes.CaptureUnavailable, "The main window has no visible size to capture.");
        }

        var dpi = new Vector(96 * window.RenderScaling, 96 * window.RenderScaling);
        cancellationToken.ThrowIfCancellationRequested();
        RenderTargetBitmap? bitmap = new(PixelSize.FromSizeWithDpi(window.Bounds.Size, dpi), dpi);
        try
        {
            bitmap.Render(window);
            var rendered = bitmap;
            var probe = window as IScreenshotCaptureProbe;
            Func<RuntimeQueryScreenshotResult> publish = () =>
            {
                using var owned = rendered;
                probe?.BeforeEncode();
                cancellationToken.ThrowIfCancellationRequested();

                // The final name appears only with the whole PNG, even if the process ends during the encode.
                var temporaryPath = Path.Combine(Path.GetDirectoryName(path)!, $".runtime-query-{Guid.NewGuid():N}.tmp");
                var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                try
                {
                    using (stream)
                    {
                        owned.Save(stream, PngBitmapEncoderOptions.Default);
                    }

                    probe?.BeforePublish();
                    cancellationToken.ThrowIfCancellationRequested();
                    var fileSize = new FileInfo(temporaryPath).Length;
                    try
                    {
                        File.Move(temporaryPath, path, overwrite: false);
                    }
                    catch (IOException) when (File.Exists(path))
                    {
                        return ScreenshotFileExists();
                    }

                    return RuntimeQueryScreenshotResult.Success(owned.PixelSize.Width, owned.PixelSize.Height, fileSize);
                }
                finally
                {
                    File.Delete(temporaryPath);
                }
            };
            bitmap = null;
            return publish;
        }
        finally
        {
            bitmap?.Dispose();
        }
    }

    // A test window implements this to act on the worker between the steps of the default capture.
    internal interface IScreenshotCaptureProbe
    {
        void BeforeEncode();

        void BeforePublish();
    }

    private static RuntimeQueryResponseEnvelope InvalidScreenshotPath()
    {
        return RuntimeQueryResponseEnvelope.Failure(
            RuntimeQueryGenericFailureCodes.InvalidArguments, "Argument '--path' must be an absolute path ending in '.png'.");
    }

    private static RuntimeQueryScreenshotResult ScreenshotFileExists()
    {
        return RuntimeQueryScreenshotResult.Failure(
            RuntimeQueryGenericFailureCodes.FileExists, "The screenshot file already exists.");
    }
}
