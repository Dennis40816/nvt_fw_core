// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text;

namespace Nvt.Core.IO;

/// <summary>Publishes UTF-8 text through <see cref="AtomicOutput"/> without creating parent folders.</summary>
public static class TextExportWriter
{
    /// <summary>Atomically replaces the target with UTF-8 text, optionally prefixed with a BOM.</summary>
    /// <param name="path">The target path, whose parent folder must exist.</param>
    /// <param name="text">The text to encode without newline conversion.</param>
    /// <param name="includeBom">Whether to prepend the UTF-8 preamble.</param>
    /// <param name="cancellationToken">Cancels writing before publication.</param>
    /// <returns>The publication task. Access errors name the target; IO errors keep their reason and add the target.</returns>
    /// <exception cref="DirectoryNotFoundException">The parent folder does not exist.</exception>
    public static Task WriteAsync(string path, string text, bool includeBom, CancellationToken cancellationToken = default)
        => WriteAsync(path, text, includeBom, AtomicOutput.WriteBytesAsync, cancellationToken);

    // Per-call publication seam permits deterministic access and IO failure tests.
    internal static async Task WriteAsync(string path, string text, bool includeBom,
        Func<string, ReadOnlyMemory<byte>, CancellationToken, Task> publish, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(text);
        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (directory is not null && !Directory.Exists(directory))
            throw new DirectoryNotFoundException($"Could not find a part of the path '{path}'.");

        var encoding = new UTF8Encoding(includeBom);
        byte[] content = encoding.GetBytes(text);
        byte[] bytes = includeBom ? [.. encoding.GetPreamble(), .. content] : content;
        try
        {
            await publish(path, bytes, cancellationToken).ConfigureAwait(false);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new UnauthorizedAccessException($"Access to the path '{path}' is denied.", ex);
        }
        catch (IOException ex)
        {
            // Keep the operating system reason: tools show this message to the user.
            throw new IOException($"{ex.Message} (export target '{path}')", ex);
        }
    }
}
