// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

namespace Nvt.Core.IO;

/// <summary>Writes an ordinary output through a temporary file in the destination directory.</summary>
public static class AtomicOutput
{
    /// <summary>Publishes the output after the writer completes, flushing and checking cancellation first.</summary>
    /// <param name="path">The destination path. Its parent directory is created if needed.</param>
    /// <param name="write">The delegate that writes to the temporary stream without closing it.</param>
    /// <param name="cancellationToken">The token passed to the writer and checked before publication.</param>
    /// <returns>A task that completes when the output has been published.</returns>
    public static Task WriteAsync(
        string path,
        Func<Stream, CancellationToken, Task> write,
        CancellationToken cancellationToken = default)
    {
        return PublishAsync(path, write, byteContract: false, CreateTemporaryStream, cancellationToken);
    }

    /// <summary>Publishes bytes through a sibling temporary file after flushing them to disk and checking cancellation.</summary>
    /// <param name="path">The destination path. Its parent directory is created if needed.</param>
    /// <param name="bytes">The bytes to write without additional encoding or transformation.</param>
    /// <param name="cancellationToken">The token passed to writing and flushing and checked before publication.</param>
    /// <returns>A task that completes when the bytes have been published.</returns>
    /// <remarks>
    /// The write and flush awaits do not capture the current context. Cancellation is not checked between writing and flushing.
    /// Temporary-file cleanup suppresses <see cref="IOException"/> and <see cref="UnauthorizedAccessException"/>.
    /// </remarks>
    public static Task WriteBytesAsync(
        string path,
        ReadOnlyMemory<byte> bytes,
        CancellationToken cancellationToken = default)
    {
        return WriteBytesAsync(path, bytes, CreateTemporaryStream, cancellationToken);
    }

    /// <summary>Publishes bytes on the calling thread through a sibling temporary file after flushing them to disk.</summary>
    /// <param name="path">The destination path. Its parent directory is created if needed.</param>
    /// <param name="bytes">The bytes to write without additional encoding or transformation.</param>
    /// <exception cref="ArgumentException"><paramref name="path"/> is empty or white space.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <remarks>
    /// For a caller that cannot await, such as a save on the UI thread. It does not block on asynchronous work and cannot be cancelled.
    /// It replaces the destination and cleans up the temporary file as
    /// <see cref="WriteBytesAsync(string, ReadOnlyMemory{byte}, CancellationToken)"/> does.
    /// </remarks>
    public static void WriteBytes(string path, ReadOnlySpan<byte> bytes)
    {
        WriteBytes(path, bytes, CreateSynchronousTemporaryStream);
    }

    /// <summary>Moves a file to a path, replacing any file that is already there.</summary>
    /// <param name="source">The file to move. It must exist.</param>
    /// <param name="target">The destination path. Its parent directory is created if needed.</param>
    /// <param name="cancellationToken">The token checked before the move and passed to a cross-volume copy.</param>
    /// <returns>A task that completes when the target holds the content of the source and the source is gone.</returns>
    /// <exception cref="FileNotFoundException"><paramref name="source"/> does not exist.</exception>
    /// <remarks>
    /// On the same volume the move replaces the target in one step. Across volumes the source is copied to a sibling temporary file
    /// of the target, flushed, published over the target as <see cref="WriteAsync(string, Func{Stream, CancellationToken, Task}, CancellationToken)"/> does, and then deleted.
    /// A cross-volume copy that fails or is cancelled leaves the source and a previous target unchanged.
    /// If deleting the source fails after the target was published, the exception reaches the caller and the target is complete.
    /// A move onto the same path does nothing.
    /// </remarks>
    public static Task MoveAsync(
        string source,
        string target,
        CancellationToken cancellationToken = default)
    {
        return MoveAsync(source, target, IsSameVolume, cancellationToken);
    }

    // The volume test is a per-call delegate so tests can drive the cross-volume branch on one disk.
    internal static async Task MoveAsync(
        string source,
        string target,
        Func<string, string, bool> isSameVolume,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        var fullSource = Path.GetFullPath(source);
        var fullTarget = Path.GetFullPath(target);
        cancellationToken.ThrowIfCancellationRequested();
        if (!File.Exists(fullSource))
        {
            throw new FileNotFoundException("The file to move does not exist.", fullSource);
        }

        if (string.Equals(fullSource, fullTarget, PathComparison))
        {
            return;
        }

        if (isSameVolume(fullSource, fullTarget))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(fullTarget) ?? throw new InvalidOperationException("Output path has no parent directory."));
            File.Move(fullSource, fullTarget, overwrite: true);
            return;
        }

        await PublishAsync(fullTarget, (stream, token) => CopySourceAsync(fullSource, stream, token),
            byteContract: false, CreateTemporaryStream, cancellationToken);
        File.Delete(fullSource);
    }

    private static bool IsSameVolume(string fullSource, string fullTarget) =>
        string.Equals(Path.GetPathRoot(fullSource), Path.GetPathRoot(fullTarget), PathComparison);

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static async Task CopySourceAsync(string source, Stream destination, CancellationToken cancellationToken)
    {
        await using var input = new FileStream(
            source,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        await input.CopyToAsync(destination, cancellationToken);
    }

    // Per-call factories let tests inject stream faults without changing global state.
    internal static Task WriteBytesAsync(
        string path,
        ReadOnlyMemory<byte> bytes,
        Func<string, FileStream> createStream,
        CancellationToken cancellationToken = default)
    {
        return PublishAsync(path, (stream, token) => stream.WriteAsync(bytes, token).AsTask(),
            byteContract: true, createStream, cancellationToken);
    }

    internal static Task WriteAsync(
        string path,
        Func<Stream, CancellationToken, Task> write,
        Func<string, FileStream> createStream,
        CancellationToken cancellationToken = default)
    {
        return PublishAsync(path, write, byteContract: false, createStream, cancellationToken);
    }

    internal static void WriteBytes(string path, ReadOnlySpan<byte> bytes, Func<string, FileStream> createStream)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var (fullPath, temporaryPath) = PrepareOutput(path);
        try
        {
            using (var stream = createStream(temporaryPath))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            MoveIntoPlace(temporaryPath, fullPath);
        }
        finally
        {
            TryDeleteTemporary(temporaryPath);
        }
    }

    private static FileStream CreateTemporaryStream(string temporaryPath) =>
        OpenTemporaryStream(temporaryPath, FileOptions.Asynchronous | FileOptions.WriteThrough);

    private static FileStream CreateSynchronousTemporaryStream(string temporaryPath) =>
        OpenTemporaryStream(temporaryPath, FileOptions.WriteThrough);

    private static FileStream OpenTemporaryStream(string temporaryPath, FileOptions options) =>
        new(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 64 * 1024, options);

    // The caller has already rejected a blank path.
    private static (string FullPath, string TemporaryPath) PrepareOutput(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath) ?? throw new InvalidOperationException("Output path has no parent directory.");
        Directory.CreateDirectory(directory);
        return (fullPath, Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp"));
    }

    private static void MoveIntoPlace(string temporaryPath, string fullPath) =>
        File.Move(temporaryPath, fullPath, overwrite: true);

    // The cleanup of the byte contract: it must not replace the error that is already on its way to the caller.
    private static void TryDeleteTemporary(string temporaryPath)
    {
        if (File.Exists(temporaryPath))
        {
            try { File.Delete(temporaryPath); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static async Task PublishAsync(
        string path,
        Func<Stream, CancellationToken, Task> write,
        bool byteContract,
        Func<string, FileStream> createStream,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(write);
        var (fullPath, temporaryPath) = PrepareOutput(path);
        try
        {
            var stream = createStream(temporaryPath);
            if (byteContract)
            {
                // The frozen NFC loop does not configure the await of DisposeAsync.
                await using (stream)
                {
                    await write(stream, cancellationToken).ConfigureAwait(false);
                    await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                    stream.Flush(flushToDisk: true);
                }
            }
            else
            {
                await using (stream)
                {
                    await write(stream, cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                    await stream.FlushAsync(cancellationToken);
                    stream.Flush(flushToDisk: true);
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            MoveIntoPlace(temporaryPath, fullPath);
        }
        catch when (!byteContract)
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            throw;
        }
        finally
        {
            if (byteContract) TryDeleteTemporary(temporaryPath);
        }
    }
}
