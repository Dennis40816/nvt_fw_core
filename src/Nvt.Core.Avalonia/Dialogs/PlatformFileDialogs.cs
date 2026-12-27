// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using Nvt.Core.IO;

namespace Nvt.Core.Avalonia.Dialogs;

/// <summary>Extracts picker paths using <see cref="Uri.LocalPath"/> for every URI scheme.</summary>
public static class StoragePickerPaths
{
    /// <summary>Gets the first selected path, or null for a null or empty selection.</summary>
    /// <param name="files">The picker result; additional selections are ignored.</param>
    /// <returns>The first URI's local path, or null.</returns>
    public static string? FirstLocalPath(IReadOnlyList<IStorageFile>? files)
        => FirstLocalPath(files, static file => file.Path);

    /// <summary>Gets the selected URI's local path, or null when the picker was cancelled.</summary>
    /// <param name="file">The selected file, or null.</param>
    /// <returns>The URI's local path, or null.</returns>
    public static string? LocalPath(IStorageFile? file) => FromUri(file?.Path);

    // Storage interfaces cannot be implemented by clients; test the shared path logic with URI values.
    internal static string? FirstLocalPath<T>(IReadOnlyList<T>? files, Func<T, Uri> getPath)
        => files is { Count: > 0 } ? FromUri(getPath(files[0])) : null;

    internal static string? FromUri(Uri? path) => path?.LocalPath;
}

/// <summary>Builds picker options from labels and filters supplied by the host.</summary>
public static class FilePickerOptionFactory
{
    /// <summary>Builds a single-file open dialog with the supplied primary filter.</summary>
    /// <param name="title">The dialog title.</param>
    /// <param name="fileTypeName">The primary filter label.</param>
    /// <param name="patterns">The primary glob patterns.</param>
    /// <param name="allFilesName">The all-files label, or null to omit that filter.</param>
    /// <returns>New open options.</returns>
    public static FilePickerOpenOptions Open(string title, string fileTypeName, IReadOnlyList<string> patterns,
        string? allFilesName = null) => new()
        {
            Title = title ?? throw new ArgumentNullException(nameof(title)),
            AllowMultiple = false,
            FileTypeFilter = Filters(fileTypeName, patterns, allFilesName),
        };

    /// <summary>Builds a save dialog without interpreting product extensions or names.</summary>
    /// <param name="title">The dialog title.</param>
    /// <param name="defaultExtension">The default extension, or null for the platform default.</param>
    /// <param name="suggestedFileName">The suggested name.</param>
    /// <param name="fileTypeName">The primary filter label.</param>
    /// <param name="patterns">The primary glob patterns.</param>
    /// <param name="allFilesName">The all-files label, or null to omit that filter.</param>
    /// <returns>New save options.</returns>
    public static FilePickerSaveOptions Save(string title, string? defaultExtension, string suggestedFileName,
        string fileTypeName, IReadOnlyList<string> patterns, string? allFilesName = null) => new()
        {
            Title = title ?? throw new ArgumentNullException(nameof(title)),
            DefaultExtension = defaultExtension,
            SuggestedFileName = suggestedFileName ?? throw new ArgumentNullException(nameof(suggestedFileName)),
            FileTypeChoices = Filters(fileTypeName, patterns, allFilesName),
        };

    /// <summary>Trims whitespace, removes one leading dot and lowercases an extension.</summary>
    /// <param name="extension">The requested extension; null is treated as empty.</param>
    /// <param name="fallback">The unchanged fallback for an empty extension.</param>
    /// <returns>The normalized extension or fallback.</returns>
    public static string NormalizeExtension(string? extension, string fallback)
    {
        ArgumentNullException.ThrowIfNull(fallback);
        string trimmed = (extension ?? string.Empty).Trim();
        if (trimmed.StartsWith('.'))
            trimmed = trimmed[1..];
        return string.IsNullOrWhiteSpace(trimmed) ? fallback : trimmed.ToLowerInvariant();
    }

    private static IReadOnlyList<FilePickerFileType> Filters(string name, IReadOnlyList<string> patterns, string? allFilesName)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(patterns);
        var primary = new FilePickerFileType(name) { Patterns = patterns.ToArray() };
        return allFilesName is null ? [primary] : [primary, new FilePickerFileType(allFilesName) { Patterns = ["*"] }];
    }
}

/// <summary>The result of saving text through a platform picker.</summary>
public enum TextExportOutcome
{
    /// <summary>No storage provider is available.</summary>
    Unavailable,
    /// <summary>The dialog closed without a selection.</summary>
    Cancelled,
    /// <summary>The text was published to the chosen path.</summary>
    Saved,
}

/// <summary>Shares clipboard and text-save platform operations; the host owns UI policy.</summary>
public static class TextExportHost
{
    /// <summary>Sets clipboard text, returning false when there is no clipboard.</summary>
    /// <param name="clipboard">The host clipboard, or null.</param>
    /// <param name="text">The complete text to copy.</param>
    /// <returns>True after setting text. Platform exceptions propagate.</returns>
    public static Task<bool> TrySetClipboardTextAsync(IClipboard? clipboard, string text)
        => TrySetClipboardTextAsync(clipboard is null ? null : clipboard.SetTextAsync, text);

    internal static async Task<bool> TrySetClipboardTextAsync(Func<string, Task>? setText, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (setText is null)
            return false;
        await setText(text);
        return true;
    }

    /// <summary>Shows caller-supplied save options and publishes text at the selected URI's local path.</summary>
    /// <param name="storageProvider">The host storage provider, or null.</param>
    /// <param name="options">The caller's save options, passed unchanged to the provider.</param>
    /// <param name="text">The text to save.</param>
    /// <param name="includeBom">Whether to prepend a UTF-8 BOM; defaults to NFH's text-save behavior.</param>
    /// <param name="cancellationToken">Cancels the write; the platform dialog has no cancellation token.</param>
    /// <returns>Unavailable, Cancelled, or Saved. Picker and writer exceptions propagate.</returns>
    public static Task<TextExportOutcome> SaveTextFileAsync(IStorageProvider? storageProvider,
        FilePickerSaveOptions options, string text, bool includeBom = true, CancellationToken cancellationToken = default)
    {
        Func<FilePickerSaveOptions, Task<Uri?>>? pick = null;
        if (storageProvider is not null)
            pick = pickerOptions => PickSaveUriAsync(storageProvider, pickerOptions);
        return SaveTextFileAsync(pick, options, text, includeBom, cancellationToken);
    }

    private static async Task<Uri?> PickSaveUriAsync(IStorageProvider storageProvider, FilePickerSaveOptions options)
        => (await storageProvider.SaveFilePickerAsync(options))?.Path;

    internal static async Task<TextExportOutcome> SaveTextFileAsync(Func<FilePickerSaveOptions, Task<Uri?>>? pick,
        FilePickerSaveOptions options, string text, bool includeBom, CancellationToken cancellationToken,
        Func<string, string, bool, CancellationToken, Task>? write = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(text);
        if (pick is null)
            return TextExportOutcome.Unavailable;
        string? path = StoragePickerPaths.FromUri(await pick(options));
        if (path is null)
            return TextExportOutcome.Cancelled;
        write ??= TextExportWriter.WriteAsync;
        await Task.Run(() => write(path, text, includeBom, cancellationToken), cancellationToken);
        return TextExportOutcome.Saved;
    }
}
