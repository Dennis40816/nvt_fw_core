// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Headless.XUnit;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Nvt.Core.Avalonia.Dialogs;
using Nvt.Core.IO;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Dialogs;

public sealed class PlatformFileDialogsStateTests
{
    [Fact]
    public void OpenFilterOwnsItsPatternsSnapshot()
    {
        string[] patterns = ["*.one", "*.two"];
        FilePickerOpenOptions options = FilePickerOptionFactory.Open("Open", "Data", patterns);

        patterns[0] = "*.changed";

        Assert.Equal(["*.one", "*.two"], Assert.Single(options.FileTypeFilter!).Patterns);
    }

    [Fact]
    public void SaveFilterOwnsItsPatternsSnapshot()
    {
        string[] patterns = ["*.one", "*.two"];
        FilePickerSaveOptions options = FilePickerOptionFactory.Save("Save", null, "Report", "Data", patterns);

        patterns[0] = "*.changed";

        Assert.Equal(["*.one", "*.two"], Assert.Single(options.FileTypeChoices!).Patterns);
    }

    [Fact]
    public void SelectedLocalFilePathDecodesSpacesAndUnicode()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("report 測試.txt");
        Uri[] selection = [new(path), new(workspace.GetPath("ignored.txt"))];

        string? selected = StoragePickerPaths.FirstLocalPath(selection, static uri => uri);

        Assert.Equal(path, selected);
    }

    [Fact]
    public async Task ClipboardSuccessWaitsForPlatformCompletion()
    {
        var completion = new SignalWait("clipboard completion");
        Task<bool> copying = TextExportHost.TrySetClipboardTextAsync(
            _ => completion.WaitAsync(TestContext.Current.CancellationToken), "text");

        Assert.False(copying.IsCompleted);
        completion.Set();

        await SignalWait.WaitAsync(copying, "clipboard result", cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(await copying);
    }

    [AvaloniaFact]
    public async Task DispatcherHandlesCallbackWhileTextExportIsBlocked()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("report.txt");
        Dispatcher dispatcher = UiTestDispatcher.Capture(this);
        var callback = new SignalWait("UI callback during text export");

        TextExportOutcome outcome = await TextExportHost.SaveTextFileAsync(_ =>
        {
            Assert.True(dispatcher.CheckAccess());
            return Task.FromResult<Uri?>(new Uri(path));
        }, new FilePickerSaveOptions(), "report", false, TestContext.Current.CancellationToken,
            (target, text, includeBom, token) =>
            {
                UiTestDispatcher.WaitForCallback(dispatcher, callback, token);
                return TextExportWriter.WriteAsync(target, text, includeBom, token);
            });

        Assert.True(callback.IsSet);
        Assert.Equal(TextExportOutcome.Saved, outcome);
        Assert.Equal("report"u8.ToArray(), TestFiles.ReadAllBytes(path));
    }

    [Fact]
    public async Task PendingPickerDoesNotPublishBeforeSelection()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("report.txt");
        var selection = new TaskCompletionSource<Uri?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<TextExportOutcome> saving = TextExportHost.SaveTextFileAsync(
            _ => selection.Task.WaitAsync(TestContext.Current.CancellationToken),
            new FilePickerSaveOptions(), "text", false, TestContext.Current.CancellationToken);

        Assert.False(saving.IsCompleted);
        Assert.Empty(Directory.GetFileSystemEntries(workspace.RootPath));
        selection.SetResult(new Uri(path));

        await SignalWait.WaitAsync(saving, "save result", cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(TextExportOutcome.Saved, await saving);
        Assert.Equal("text"u8.ToArray(), TestFiles.ReadAllBytes(path));
    }

    [Fact]
    public async Task CancellationWhilePickerIsOpenPreservesExistingFile()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("report.txt");
        TestFiles.WriteAllBytes(path, "original"u8.ToArray());
        using var cancellation = new CancellationTokenSource();
        var selection = new TaskCompletionSource<Uri?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Exception? error = await Record.ExceptionAsync(async () =>
        {
            Task<TextExportOutcome> saving = TextExportHost.SaveTextFileAsync(
                _ => selection.Task.WaitAsync(TestContext.Current.CancellationToken),
                new FilePickerSaveOptions(), "replacement", false, cancellation.Token);
            await cancellation.CancelAsync();
            selection.SetResult(new Uri(path));
            await SignalWait.WaitAsync(saving, "cancelled save result", cancellationToken: TestContext.Current.CancellationToken);
        });

        Assert.IsAssignableFrom<OperationCanceledException>(error);
        Assert.Equal("original"u8.ToArray(), TestFiles.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFileSystemEntries(workspace.RootPath));
    }

    [Fact]
    public async Task PickerCancellationReachesCaller()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => TextExportHost.SaveTextFileAsync(
            _ => Task.FromCanceled<Uri?>(cancellation.Token), new FilePickerSaveOptions(), "text", true,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SavingReplacesExistingContentWithUtf8AndPreservesLineEndings()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("report.txt");
        TestFiles.WriteAllBytes(path, "a much longer previous export"u8.ToArray());

        TextExportOutcome outcome = await TextExportHost.SaveTextFileAsync(
            _ => Task.FromResult<Uri?>(new Uri(path)), new FilePickerSaveOptions(), "測試\r\n\n", false,
            TestContext.Current.CancellationToken);

        Assert.Equal(TextExportOutcome.Saved, outcome);
        Assert.Equal(new byte[] { 230, 184, 172, 232, 169, 166, 13, 10, 10 }, TestFiles.ReadAllBytes(path));
    }
}
