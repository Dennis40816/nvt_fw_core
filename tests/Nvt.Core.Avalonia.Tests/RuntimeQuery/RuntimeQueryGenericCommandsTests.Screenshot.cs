// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Nvt.Core.Avalonia.RuntimeQuery;
using Nvt.Core.Avalonia.Tests.Testing;
using Nvt.Core.RuntimeQuery;
using Nvt.Core.TestSupport;
using Xunit;
using TestFiles = Nvt.Core.TestSupport.TestFiles;

namespace Nvt.Core.Avalonia.Tests.RuntimeQuery;

public sealed partial class RuntimeQueryGenericCommandsTests
{
    /// <summary>Invalid paths fail before the capture delegate or main-window lookup runs.</summary>
    [AvaloniaTheory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    [InlineData("capture.png")]
    [InlineData("wrong-extension")]
    [InlineData("root-relative")]
    public async Task ScreenshotRejectsInvalidPathBeforeCapture(string? value)
    {
        if (value == "root-relative" && !OperatingSystem.IsWindows())
        {
            Assert.Skip("Root-relative paths are invalid only on Windows.");
        }

        using var workspace = TestWorkspace.Create();
        var path = value switch
        {
            "wrong-extension" => workspace.GetPath("capture.jpg"),
            "root-relative" => Path.DirectorySeparatorChar + "capture.png",
            _ => value
        };
        var options = Options() with
        {
            GetMainWindow = () => throw new InvalidOperationException("Path checks must precede window lookup."),
            CaptureScreenshot = (_, _) => throw new InvalidOperationException("Path checks must precede capture.")
        };
        AssertFailure(await Router(options).RouteAsync("screenshot", ConfirmedScreenshotArgs(path), TestContext.Current.CancellationToken),
            "INVALID_ARGUMENTS", "Argument '--path' must be an absolute path ending in '.png'.");
        Assert.Empty(Directory.GetFiles(workspace.RootPath));
    }

    /// <summary>An existing destination remains unchanged and prevents either capture path.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ScreenshotDoesNotReplaceExistingFile(bool customCapture)
    {
        using var workspace = TestWorkspace.Create();
        var path = workspace.GetPath("capture.png");
        byte[] original = [1, 2, 3, 4];
        TestFiles.WriteAllBytes(path, original, FileShare.Read);
        var options = Options() with
        {
            GetMainWindow = () => throw new InvalidOperationException("Existing files must precede window lookup."),
            CaptureScreenshot = customCapture
                ? (_, _) => throw new InvalidOperationException("Existing files must precede capture.")
                : null
        };
        AssertFailure(await Router(options).RouteAsync("screenshot", ConfirmedScreenshotArgs(path), TestContext.Current.CancellationToken),
            "FILE_EXISTS", "The screenshot file already exists.");
        Assert.Equal(original, TestFiles.ReadAllBytes(path));
        Assert.Equal(new[] { path }, Directory.GetFiles(workspace.RootPath));
    }

    /// <summary>Encoding runs off the UI thread and the final name appears only after the whole PNG is written.</summary>
    [AvaloniaFact]
    public async Task DispatcherHandlesCallbackWhileScreenshotEncodingIsBlocked()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("capture.png");
        CancellationToken token = TestContext.Current.CancellationToken;
        var encoding = new SignalWait("UI callback during PNG encoding");
        Dispatcher? dispatcher = null;
        bool publishing = false;
        Window window = CaptureWindow(
            beforeEncode: () =>
            {
                Assert.False(File.Exists(path));
                UiTestDispatcher.WaitForCallback(dispatcher!, encoding, token);
            },
            beforePublish: () =>
            {
                publishing = true;
                Assert.False(File.Exists(path));
            });
        try
        {
            window.Show();
            dispatcher = UiTestDispatcher.Capture(window);

            RuntimeQueryResponseEnvelope response = await Router(Options(window)).RouteAsync(
                "screenshot", ConfirmedScreenshotArgs(path), token);

            Assert.True(encoding.IsSet);
            Assert.True(publishing);
            Assert.True(response.Ok);
            Assert.Equal([path], Directory.GetFiles(workspace.RootPath));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Cancellation before the encode leaves no file.</summary>
    [AvaloniaFact]
    public async Task ScreenshotCancellationBeforeCreateLeavesNoFile()
    {
        using var workspace = TestWorkspace.Create();
        using var cancellation = new CancellationTokenSource();
        string path = workspace.GetPath("capture.png");
        Window window = CaptureWindow(
            beforeEncode: cancellation.Cancel,
            beforePublish: () => Assert.Fail("Cancellation must stop the capture."));
        try
        {
            window.Show();
            OperationCanceledException error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                Router(Options(window)).RouteAsync("screenshot", ConfirmedScreenshotArgs(path), cancellation.Token));

            Assert.Equal(cancellation.Token, error.CancellationToken);
            Assert.Empty(Directory.GetFiles(workspace.RootPath));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>A failure before the publish removes the temporary file and keeps the original error.</summary>
    [AvaloniaFact]
    public async Task ScreenshotWriteFailureLeavesNoFile()
    {
        using var workspace = TestWorkspace.Create();
        var expected = new IOException("Synthetic write failure.");
        string path = workspace.GetPath("capture.png");
        Window window = CaptureWindow(beforePublish: () => throw expected);
        try
        {
            window.Show();
            IOException error = await Assert.ThrowsAsync<IOException>(() =>
                Router(Options(window)).RouteAsync("screenshot", ConfirmedScreenshotArgs(path), TestContext.Current.CancellationToken));

            Assert.Same(expected, error);
            Assert.Empty(Directory.GetFiles(workspace.RootPath));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>A screenshot below a Unix directory link gets the permissions of a normal new file.</summary>
    [AvaloniaFact]
    public async Task ScreenshotThroughDirectoryLinkUsesNormalUnixPermissions()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Unix file permissions require a Unix host.");
            return;
        }

        using var workspace = TestWorkspace.Create();
        string directory = workspace.GetPath("output");
        Directory.CreateDirectory(directory);
        Directory.CreateSymbolicLink(workspace.GetPath("link"), directory);
        string reference = workspace.GetPath("output/reference");
        TestFiles.WriteAllBytes(reference, []);
        string path = workspace.GetPath("link/capture.png");
        Window window = CaptureWindow();
        try
        {
            window.Show();
            RuntimeQueryResponseEnvelope response = await Router(Options(window)).RouteAsync(
                "screenshot", ConfirmedScreenshotArgs(path), TestContext.Current.CancellationToken);

            Assert.True(response.Ok);
            Assert.Equal(File.GetUnixFileMode(reference), File.GetUnixFileMode(workspace.GetPath("output/capture.png")));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Only confirmed capture writes a PNG at the current size and scaling.</summary>
    [AvaloniaTheory]
    [InlineData(1.0, 160, 96)]
    [InlineData(1.5, 240, 144)]
    public async Task ScreenshotWritesLaidOutPngWithoutTemporaryFiles(double scaling, int width, int height)
    {
        using var workspace = TestWorkspace.Create();
        var path = workspace.GetPath("capture.PNG");
        var window = CaptureWindow();
        try
        {
            window.Show();
            window.SetRenderScaling(scaling);
            var content = new Border { Background = Brushes.Red };
            window.Content = content;
            Assert.False(content.IsArrangeValid);
            var router = Router(Options(window));
            var token = TestContext.Current.CancellationToken;
            AssertFailure(await router.RouteAsync("screenshot", Arg("path", path), token),
                "CONFIRMATION_REQUIRED", "Command 'screenshot' writes files or changes data. Add --confirm to run it.");
            Assert.Empty(Directory.GetFiles(workspace.RootPath));

            var response = await router.RouteAsync("screenshot", ConfirmedScreenshotArgs(path), token);
            Assert.True(content.IsArrangeValid);
            Assert.Equal(new Size(160, 96), content.Bounds.Size);
            using var image = new Bitmap(path);
            Assert.Equal(new PixelSize(width, height), image.PixelSize);
            var bytes = TestFiles.ReadAllBytes(path);
            Assert.Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, bytes.Take(8));
            AssertSuccess(response, JsonSerializer.Serialize(new
            {
                path,
                pixelWidth = width,
                pixelHeight = height,
                fileSize = (long)bytes.Length
            }, RuntimeQueryProtocol.CompactJsonOptions));
            Assert.Equal(new[] { path }, Directory.GetFiles(workspace.RootPath));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>The saved pixels cover the whole window at its render scaling.</summary>
    [AvaloniaTheory]
    [InlineData(1.0, 160, 96)]
    [InlineData(1.5, 240, 144)]
    public async Task ScreenshotSavesTheWindowContentAtItsScaling(double scaling, int width, int height)
    {
        using var workspace = TestWorkspace.Create();
        var path = workspace.GetPath("capture.png");
        var window = CaptureWindow();
        try
        {
            window.Show();
            window.SetRenderScaling(scaling);
            var content = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
            content.Children.Add(new Border { Background = Brushes.Lime });
            var right = new Border { Background = Brushes.Black };
            Grid.SetColumn(right, 1);
            content.Children.Add(right);
            window.Content = content;

            var response = await Router(Options(window)).RouteAsync("screenshot", ConfirmedScreenshotArgs(path), TestContext.Current.CancellationToken);

            Assert.True(response.Ok);
            using var image = new Bitmap(path);
            // Opaque green and black read the same in BGRA and RGBA order.
            byte[] green = [0, 255, 0, 255];
            byte[] black = [0, 0, 0, 255];
            Assert.Equal(green, CapturedFramePixels.Read(image, new PixelRect(1, 1, 1, 1)));
            Assert.Equal(green, CapturedFramePixels.Read(image, new PixelRect((width / 2) - 2, height - 2, 1, 1)));
            Assert.Equal(black, CapturedFramePixels.Read(image, new PixelRect((width / 2) + 1, 1, 1, 1)));
            Assert.Equal(black, CapturedFramePixels.Read(image, new PixelRect(width - 2, height - 2, 1, 1)));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>A folder at the destination counts as an existing file and stops both capture paths.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ScreenshotTreatsDestinationFolderAsExisting(bool customCapture)
    {
        using var workspace = TestWorkspace.Create();
        var path = workspace.GetPath("destination.png");
        Directory.CreateDirectory(path);
        var options = Options() with
        {
            GetMainWindow = () => throw new InvalidOperationException("Existing folders must precede window lookup."),
            CaptureScreenshot = customCapture
                ? (_, _) => throw new InvalidOperationException("Existing folders must precede capture.")
                : null
        };
        AssertFailure(await Router(options).RouteAsync("screenshot", ConfirmedScreenshotArgs(path), TestContext.Current.CancellationToken),
            "FILE_EXISTS", "The screenshot file already exists.");
        Assert.Empty(Directory.GetFiles(workspace.RootPath));
        Assert.True(Directory.Exists(path));
    }

    /// <summary>A missing parent folder fails before either capture path runs.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ScreenshotRejectsMissingFolder(bool customCapture)
    {
        using var workspace = TestWorkspace.Create();
        var path = workspace.GetPath("missing/capture.png");
        var options = Options() with
        {
            GetMainWindow = () => throw new InvalidOperationException("Folder checks must precede window lookup."),
            CaptureScreenshot = customCapture
                ? (_, _) => throw new InvalidOperationException("Folder checks must precede capture.")
                : null
        };
        AssertFailure(await Router(options).RouteAsync("screenshot", ConfirmedScreenshotArgs(path), TestContext.Current.CancellationToken),
            "INVALID_ARGUMENTS", "The folder for '--path' does not exist.");
        Assert.False(Directory.Exists(Path.GetDirectoryName(path)));
    }

    /// <summary>The default capture refuses a minimized window and writes nothing.</summary>
    [AvaloniaFact]
    public async Task ScreenshotRefusesMinimizedWindow()
    {
        using var workspace = TestWorkspace.Create();
        var path = workspace.GetPath("capture.png");
        var window = CaptureWindow();
        try
        {
            window.Show();
            window.WindowState = WindowState.Minimized;
            AssertFailure(await Router(Options(window)).RouteAsync("screenshot", ConfirmedScreenshotArgs(path), TestContext.Current.CancellationToken),
                "CAPTURE_UNAVAILABLE", "The main window has no visible size to capture.");
            Assert.Empty(Directory.GetFiles(workspace.RootPath));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>A destination created during render survives the default capture, which never replaces a file.</summary>
    [AvaloniaFact]
    public async Task ScreenshotHandlesFileAppearingAfterInitialCheck()
    {
        using var workspace = TestWorkspace.Create();
        var path = workspace.GetPath("capture.png");
        var window = CaptureWindow();
        try
        {
            window.Show();
            window.Content = new RacingCaptureContent(path);
            AssertFailure(await Router(Options(window)).RouteAsync("screenshot", ConfirmedScreenshotArgs(path), TestContext.Current.CancellationToken),
                "FILE_EXISTS", "The screenshot file already exists.");
            Assert.Equal("racing file", TestFiles.ReadAllText(path));
            Assert.Equal(new[] { path }, Directory.GetFiles(workspace.RootPath));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Default capture reports the exact missing-window failure after valid path checks.</summary>
    [AvaloniaFact]
    public async Task ScreenshotWithoutMainWindowReturnsFailure()
    {
        using var workspace = TestWorkspace.Create();
        AssertFailure(await Router(Options()).RouteAsync("screenshot", ConfirmedScreenshotArgs(workspace.GetPath("capture.png")), TestContext.Current.CancellationToken),
            "NO_MAIN_WINDOW", "The main window is not available.");
        Assert.Empty(Directory.GetFiles(workspace.RootPath));
    }

    /// <summary>A replacement gets the absolute path and invocation token before any Core layout or window lookup.</summary>
    [AvaloniaFact]
    public async Task ScreenshotDelegateOwnsLayoutAndReturnsExactData()
    {
        using var cancellation = new CancellationTokenSource();
        using var workspace = TestWorkspace.Create();
        var path = workspace.GetPath("capture.PNG");
        var suppliedPath = Path.Combine(workspace.RootPath, ".", "capture.PNG");
        var calls = 0;
        var options = Options() with
        {
            // Core can lay out only a window it got here, so any lookup fails the test.
            GetMainWindow = () => throw new InvalidOperationException("Custom capture owns window lookup and layout."),
            CaptureScreenshot = CaptureAsync
        };
        var response = await Router(options).RouteAsync("screenshot", ConfirmedScreenshotArgs(suppliedPath), cancellation.Token);
        AssertSuccess(response, JsonSerializer.Serialize(new
        {
            path,
            pixelWidth = 17,
            pixelHeight = 19,
            fileSize = 23L
        }, RuntimeQueryProtocol.CompactJsonOptions));
        Assert.Equal(1, calls);
        Assert.Empty(Directory.GetFiles(workspace.RootPath));

        async Task<RuntimeQueryScreenshotResult> CaptureAsync(string receivedPath, CancellationToken token)
        {
            calls++;
            Assert.Equal(path, receivedPath);
            Assert.Equal(cancellation.Token, token);
            await Task.Yield();
            return RuntimeQueryScreenshotResult.Success(17, 19, 23);
        }
    }

    /// <summary>Tool capture failures keep their code, message and error instance unchanged.</summary>
    [AvaloniaTheory]
    [InlineData("PROTECTED_PATH", "  This destination is protected.\nChoose another folder.  ")]
    [InlineData("FILE_EXISTS", "The destination appeared during capture.")]
    public async Task ScreenshotReturnsToolFailureUnchanged(string code, string message)
    {
        using var workspace = TestWorkspace.Create();
        var result = RuntimeQueryScreenshotResult.Failure(code, message);
        var options = Options() with { CaptureScreenshot = (_, _) => Task.FromResult(result) };
        var response = await Router(options).RouteAsync("screenshot", ConfirmedScreenshotArgs(workspace.GetPath("capture.png")), TestContext.Current.CancellationToken);
        AssertFailure(response, code, message);
        Assert.Same(result.Error, response.Error);
        Assert.Empty(Directory.GetFiles(workspace.RootPath));
    }

    /// <summary>Synchronous and asynchronous delegate exceptions escape unchanged.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ScreenshotDelegateExceptionsEscape(bool asynchronous)
    {
        using var workspace = TestWorkspace.Create();
        var expected = new InvalidOperationException("Synthetic capture failure.");
        var options = Options() with
        {
            CaptureScreenshot = (_, _) => asynchronous ? Task.FromException<RuntimeQueryScreenshotResult>(expected) : throw expected
        };
        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Router(options).RouteAsync("screenshot", ConfirmedScreenshotArgs(workspace.GetPath("capture.png")), TestContext.Current.CancellationToken));
        Assert.Same(expected, actual);
        Assert.Empty(Directory.GetFiles(workspace.RootPath));
    }

    private static Dictionary<string, string> ConfirmedScreenshotArgs(string? path)
    {
        var args = Arg("confirm", "true");
        if (path is not null)
        {
            args["path"] = path;
        }

        return args;
    }

    private static ProbeWindow CaptureWindow(Action? beforeEncode = null, Action? beforePublish = null) =>
        new ProbeWindow(beforeEncode, beforePublish)
        {
            Width = 160,
            Height = 96,
            Background = Brushes.White,
            Content = new Border { Background = Brushes.Red }
        };

    private sealed class ProbeWindow(Action? beforeEncode, Action? beforePublish)
        : Window, RuntimeQueryGenericCommands.IScreenshotCaptureProbe
    {
        protected override Type StyleKeyOverride => typeof(Window);

        public void BeforeEncode() => beforeEncode?.Invoke();

        public void BeforePublish() => beforePublish?.Invoke();
    }

    private sealed class RacingCaptureContent(string path) : Control
    {
        public override void Render(DrawingContext context)
        {
            base.Render(context);
            TestFiles.WriteAllText(path, "racing file");
        }
    }

}
