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
            result = await CaptureWindowAsync(window, path, cancellationToken);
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

    private static Task<RuntimeQueryScreenshotResult> CaptureWindowAsync(Window window, string path, CancellationToken cancellationToken)
    {
        return CaptureWindowAsync(window, path, temporaryPath =>
        {
            File.Move(temporaryPath, path, overwrite: false);
        }, beforeEncode: null, beforePublish: null, cancellationToken);
    }

    internal static async Task<RuntimeQueryScreenshotResult> CaptureWindowAsync(Window window, string path,
        Action<string> publish, Action? beforeEncode, Action? beforePublish, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        window.UpdateLayout();
        if (window.WindowState == WindowState.Minimized || window.Bounds.Width <= 0 || window.Bounds.Height <= 0)
        {
            return RuntimeQueryScreenshotResult.Failure(
                RuntimeQueryGenericFailureCodes.CaptureUnavailable, "The main window has no visible size to capture.");
        }

        var dpi = new Vector(96 * window.RenderScaling, 96 * window.RenderScaling);
        using var bitmap = new RenderTargetBitmap(PixelSize.FromSizeWithDpi(window.Bounds.Size, dpi), dpi);
        cancellationToken.ThrowIfCancellationRequested();
        bitmap.Render(window);
        return await Task.Run(() =>
        {
            string temporaryPath = Path.Combine(Path.GetDirectoryName(path)!, $".runtime-query-{Guid.NewGuid():N}.tmp");
            var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            try
            {
                long fileSize;
                using (stream)
                {
                    beforeEncode?.Invoke();
                    bitmap.Save(stream, PngBitmapEncoderOptions.Default);
                    stream.Flush(flushToDisk: true);
                    fileSize = stream.Length;
                }

                beforePublish?.Invoke();
                cancellationToken.ThrowIfCancellationRequested();
                publish(temporaryPath);
                return RuntimeQueryScreenshotResult.Success(bitmap.PixelSize.Width, bitmap.PixelSize.Height, fileSize);
            }
            catch (IOException) when (File.Exists(path))
            {
                return ScreenshotFileExists();
            }
            finally
            {
                File.Delete(temporaryPath);
            }
        }, cancellationToken);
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
