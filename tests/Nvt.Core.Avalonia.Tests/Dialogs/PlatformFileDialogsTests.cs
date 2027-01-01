// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Reflection;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Nvt.Core.Avalonia.Dialogs;
using Nvt.Core.TestSupport;
using Xunit;

namespace Nvt.Core.Avalonia.Tests.Dialogs;

public sealed class PlatformFileDialogsTests
{
    [Fact]
    public void EmptyAndCancelledSelectionsHaveNoPath()
    {
        Assert.Null(StoragePickerPaths.FirstLocalPath(null));
        Assert.Null(StoragePickerPaths.FirstLocalPath([]));
        Assert.Null(StoragePickerPaths.LocalPath(null));
    }

    [Theory]
    [InlineData("file:///C:/export%20%E6%B8%AC%E8%A9%A6.txt")]
    [InlineData("content://provider/export%20%E6%B8%AC%E8%A9%A6.txt")]
    public void FirstSelectionUsesUriLocalPathIncludingNonFileScheme(string value)
    {
        var uri = new Uri(value);
        Assert.Equal(uri.LocalPath, StoragePickerPaths.FirstLocalPath([uri, new Uri("file:///ignored")], static item => item));
        Assert.Equal(uri.LocalPath, StoragePickerPaths.FromUri(uri));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("All files")]
    public void OptionsKeepCallerLabelsPatternsAndSaveDefaults(string? allFilesName)
    {
        string[] patterns = ["*.one", "*.two"];
        var open = FilePickerOptionFactory.Open("Open", "Data", patterns, allFilesName);
        var save = FilePickerOptionFactory.Save("Save", ".ONE", "sample.one", "Data", patterns, allFilesName);
        Assert.Equal("Open", open.Title);
        Assert.False(open.AllowMultiple);
        Assert.Equal("Save", save.Title);
        Assert.Equal(".ONE", save.DefaultExtension);
        Assert.Equal("sample.one", save.SuggestedFileName);
        Assert.Equal(allFilesName is null ? 1 : 2, open.FileTypeFilter!.Count);
        Assert.Equal(open.FileTypeFilter.Count, save.FileTypeChoices!.Count);
        Assert.Equal("Data", open.FileTypeFilter[0].Name);
        Assert.Equal(patterns, open.FileTypeFilter[0].Patterns);
        Assert.Equal(patterns, save.FileTypeChoices[0].Patterns);
        Assert.Equal(allFilesName, open.FileTypeFilter.Skip(1).FirstOrDefault()?.Name);
        string[] expectedAllPatterns = allFilesName is null ? [] : ["*"];
        Assert.Equal(expectedAllPatterns, save.FileTypeChoices.Skip(1).SelectMany(type => type.Patterns!));
    }

    [Theory]
    [InlineData(" .CsV ", "csv")]
    [InlineData("..C", ".c")]
    [InlineData(".", "DAT")]
    [InlineData(" ", "DAT")]
    [InlineData(null, "DAT")]
    public void ExtensionNormalizationPreservesFallback(string? extension, string expected)
        => Assert.Equal(expected, FilePickerOptionFactory.NormalizeExtension(extension, "DAT"));

    [Fact]
    public async Task MissingClipboardReturnsFalse()
        => Assert.False(await TextExportHost.TrySetClipboardTextAsync((IClipboard?)null, "text"));

    [Fact]
    public async Task ClipboardCopiesTextAndPropagatesPlatformFailure()
    {
        string? copied = null;
        Assert.True(await TextExportHost.TrySetClipboardTextAsync(text => { copied = text; return Task.CompletedTask; }, "測試\r\n"));
        Assert.Equal("測試\r\n", copied);
        var failure = new InvalidOperationException("clipboard unavailable");
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TextExportHost.TrySetClipboardTextAsync(_ => Task.FromException(failure), "text")));
    }

    [Fact]
    public async Task MissingStorageAndClosedPickerReturnDistinctOutcomes()
    {
        var options = new FilePickerSaveOptions();
        Assert.Equal(TextExportOutcome.Unavailable, await TextExportHost.SaveTextFileAsync(
            (IStorageProvider?)null, options, "text", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Equal(TextExportOutcome.Cancelled, await TextExportHost.SaveTextFileAsync(
            _ => Task.FromResult<Uri?>(null), options, "text", true, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavePassesOptionsUnchangedAndWritesBeforeReturningSaved(bool includeBom)
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("export 測試.txt");
        var options = new FilePickerSaveOptions { Title = "Caller title" };
        var result = await TextExportHost.SaveTextFileAsync(selected =>
        {
            Assert.Same(options, selected);
            return Task.FromResult<Uri?>(new Uri(path));
        }, options, "text", includeBom, TestContext.Current.CancellationToken);
        Assert.Equal(TextExportOutcome.Saved, result);
        Assert.Equal(includeBom ? new byte[] { 239, 187, 191, 116, 101, 120, 116 } : "text"u8.ToArray(), TestFiles.ReadAllBytes(path));
    }

    [Fact]
    public async Task StorageProviderSelectionReceivesTheOptionsAndTheRequestedEncoding()
    {
        using var workspace = TestWorkspace.Create();
        string path = workspace.GetPath("report.txt");
        var options = new FilePickerSaveOptions { Title = "Caller title" };
        FilePickerSaveOptions? shown = null;
        IStorageFile file = StorageStub.Create<IStorageFile>(
            (method, _) => method == "get_Path" ? new Uri(path) : throw new NotSupportedException(method));
        IStorageProvider provider = StorageStub.Create<IStorageProvider>((method, args) =>
        {
            Assert.Equal(nameof(IStorageProvider.SaveFilePickerAsync), method);
            shown = (FilePickerSaveOptions)args[0]!;
            return Task.FromResult<IStorageFile?>(file);
        });

        TextExportOutcome outcome = await TextExportHost.SaveTextFileAsync(
            provider, options, "text", includeBom: false, TestContext.Current.CancellationToken);

        Assert.Equal(TextExportOutcome.Saved, outcome);
        Assert.Same(options, shown);
        Assert.Equal("text"u8.ToArray(), TestFiles.ReadAllBytes(path));
    }

    [Fact]
    public async Task PickerAndWriterFailuresReachCaller()
    {
        var options = new FilePickerSaveOptions();
        var failure = new InvalidOperationException("picker failed");
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => TextExportHost.SaveTextFileAsync(
            _ => Task.FromException<Uri?>(failure), options, "text", true, TestContext.Current.CancellationToken)));
        using var workspace = TestWorkspace.Create();
        await Assert.ThrowsAsync<DirectoryNotFoundException>(() => TextExportHost.SaveTextFileAsync(
            _ => Task.FromResult<Uri?>(new Uri(workspace.GetPath("missing/export.txt"))), options, "text", true,
            TestContext.Current.CancellationToken));
        Assert.Empty(Directory.GetFileSystemEntries(workspace.RootPath));
    }
}

/// <summary>Stands in for Avalonia storage interfaces, which client code may not implement.</summary>
public class StorageStub : DispatchProxy
{
    private Func<string, object?[], object?> _call = null!;

    internal static T Create<T>(Func<string, object?[], object?> call)
        where T : class
    {
        T proxy = DispatchProxy.Create<T, StorageStub>();
        ((StorageStub)(object)proxy)._call = call;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => _call(targetMethod!.Name, args ?? []);
}
