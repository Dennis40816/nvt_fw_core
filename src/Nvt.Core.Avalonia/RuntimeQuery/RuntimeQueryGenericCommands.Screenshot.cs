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
            result = await CaptureWindowAsync(window, path, beforeEncode: null, afterCreate: null, cancellationToken);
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

    internal static async Task<RuntimeQueryScreenshotResult> CaptureWindowAsync(Window window, string path,
        Action? beforeEncode, Action? afterCreate, CancellationToken cancellationToken)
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
            beforeEncode?.Invoke();
            using var png = new MemoryStream();
            bitmap.Save(png, PngBitmapEncoderOptions.Default);
            cancellationToken.ThrowIfCancellationRequested();

            // CreateNew never replaces a file. Only a file this call created is deleted after a failed write.
            FileStream file;
            try
            {
                file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            }
            catch (IOException) when (File.Exists(path))
            {
                return ScreenshotFileExists();
            }

            try
            {
                using (file)
                {
                    afterCreate?.Invoke();
                    png.WriteTo(file);
                    file.Flush(flushToDisk: true);
                }
            }
            catch
            {
                File.Delete(path);
                throw;
            }

            return RuntimeQueryScreenshotResult.Success(bitmap.PixelSize.Width, bitmap.PixelSize.Height, png.Length);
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
