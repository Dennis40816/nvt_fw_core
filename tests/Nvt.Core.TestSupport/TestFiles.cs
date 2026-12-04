// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using System.Text;

namespace Nvt.Core.TestSupport;

/// <summary>Reads and writes synthetic fixture files for a test, through streams.</summary>
/// <remarks>
/// The <c>File.ReadAll*</c> and <c>File.WriteAll*</c> shortcuts are banned in every project, because production code
/// must use the protected writer. A test that needs a plain fixture file uses these helpers instead of repeating the
/// stream code. This class owns plain fixture I/O and no-replace fixture moves; production output uses its protected writer.
/// Use these helpers only on paths inside a test-owned workspace, including a <see cref="TestWorkspace"/>.
/// </remarks>
public static class TestFiles
{
    /// <summary>Creates or replaces a file with the bytes.</summary>
    /// <param name="path">The file path. The parent folder must exist.</param>
    /// <param name="bytes">The content.</param>
    public static void WriteAllBytes(string path, byte[] bytes) => WriteAllBytes(path, bytes, FileShare.None);

    /// <summary>Creates or replaces a fixture with explicit sharing for concurrent readers.</summary>
    /// <param name="path">The file path. The parent folder must exist.</param>
    /// <param name="bytes">The content.</param>
    /// <param name="share">The access allowed to other handles while writing.</param>
    internal static void WriteAllBytes(string path, byte[] bytes, FileShare share)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(bytes);
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, share);
        stream.Write(bytes);
    }

    /// <summary>Reads the complete bytes of a fixture, sharing it with other readers.</summary>
    /// <param name="path">The file path.</param>
    /// <returns>The file content.</returns>
    internal static byte[] ReadAllBytes(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }

    /// <summary>Reads the complete fixture bytes asynchronously, sharing with other readers.</summary>
    /// <param name="path">The file path.</param>
    /// <param name="cancellationToken">Cancels the read, including before opening the file.</param>
    /// <returns>The file content.</returns>
    internal static async Task<byte[]> ReadAllBytesAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var bytes = new MemoryStream();
        await stream.CopyToAsync(bytes, cancellationToken).ConfigureAwait(false);
        return bytes.ToArray();
    }

    /// <summary>Reads the complete fixture text as UTF-8, detecting a BOM.</summary>
    /// <param name="path">The file path.</param>
    /// <returns>The file content.</returns>
    internal static string ReadAllText(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var reader = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    /// <summary>Reads the complete fixture text asynchronously as UTF-8, detecting a BOM.</summary>
    /// <param name="path">The file path.</param>
    /// <param name="cancellationToken">Cancels the read, including before opening the file.</param>
    /// <returns>The file content.</returns>
    internal static async Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Creates or replaces a fixture asynchronously, allowing concurrent readers.</summary>
    /// <param name="path">The file path. The parent folder must exist.</param>
    /// <param name="bytes">The content.</param>
    /// <param name="cancellationToken">Cancels the write, including before opening the file.</param>
    /// <returns>The write operation.</returns>
    internal static async Task WriteAllBytesAsync(string path, byte[] bytes, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(bytes);
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read,
            bufferSize: 4096, FileOptions.Asynchronous);
        await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Creates or replaces a fixture with strict UTF-8, without a BOM or an added newline.</summary>
    /// <param name="path">The file path. The parent folder must exist.</param>
    /// <param name="contents">The text, or null for an empty file.</param>
    internal static void WriteAllText(string path, string? contents)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var writer = new StreamWriter(path, append: false, new UTF8Encoding(false, true));
        writer.Write(contents);
    }

    /// <summary>Writes strict UTF-8 asynchronously, without a BOM or an added newline, allowing readers.</summary>
    /// <param name="path">The file path. The parent folder must exist.</param>
    /// <param name="contents">The text, or null for an empty file.</param>
    /// <param name="cancellationToken">Cancels the write, including before opening the file.</param>
    /// <returns>The write operation.</returns>
    internal static async Task WriteAllTextAsync(string path, string? contents, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();
        byte[] bytes = new UTF8Encoding(false, true).GetBytes(contents ?? string.Empty);
        await WriteAllBytesAsync(path, bytes, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Moves a fixture without replacing an existing destination.</summary>
    /// <remarks>Uses the filesystem move so fixture metadata and rename behavior are retained.</remarks>
    /// <param name="sourcePath">The existing fixture path.</param>
    /// <param name="destinationPath">The new path inside the test workspace.</param>
    internal static void Move(string sourcePath, string destinationPath) => new FileInfo(sourcePath).MoveTo(destinationPath);

    /// <summary>Reads every line of a UTF-8 text file.</summary>
    /// <param name="path">The file path.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The lines without their line terminators.</returns>
    public static async Task<string[]> ReadLinesAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var lines = new List<string>();
        using var reader = new StreamReader(path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        string? line;
        while ((line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false)) is not null)
        {
            lines.Add(line);
        }
        return [.. lines];
    }
}
