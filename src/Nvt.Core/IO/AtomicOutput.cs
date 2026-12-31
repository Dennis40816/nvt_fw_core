// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using System.ComponentModel;
using System.Runtime.InteropServices;
using Nvt.Core.Files;

namespace Nvt.Core.IO;

/// <summary>Writes an ordinary output through a temporary file in the destination directory.</summary>
public static partial class AtomicOutput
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
        return WriteAsync(path, write, CreateTemporaryStream, cancellationToken);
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

    /// <summary>Moves a file to a path, replacing any file that is already there.</summary>
    /// <param name="source">The file to move. It must exist.</param>
    /// <param name="target">The destination path. Its parent directory is created if needed.</param>
    /// <param name="cancellationToken">The token checked before the move and passed to a cross-volume copy.</param>
    /// <returns>A task that completes when the move succeeds or both paths name the same entry.</returns>
    /// <exception cref="FileNotFoundException"><paramref name="source"/> does not exist.</exception>
    /// <remarks>
    /// Unix copies only on EXDEV, using the source's ordinary permissions subject to the umask.
    /// The same name in two mounts of the same directory is a no-op. Windows copies when the path roots differ.
    /// The copy goes to a sibling temporary file, which is flushed and published over the target as
    /// <see cref="WriteAsync(string, Func{Stream, CancellationToken, Task}, CancellationToken)"/> does, before deleting the source.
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

        if (OperatingSystem.IsWindows() && isSameVolume(fullSource, fullTarget))
        {
            CreateOutputDirectory(fullTarget);
            File.Move(fullSource, fullTarget, overwrite: true);
            return;
        }

        await RenameOrCopyAsync(fullSource, fullTarget, renameUnix: null, cancellationToken);
    }

    private static bool IsSameVolume(string fullSource, string fullTarget) =>
        string.Equals(Path.GetPathRoot(fullSource), Path.GetPathRoot(fullTarget), PathComparison);

    // Tests can supply Unix rename and stat results and a failing stream on any host.
    internal static async Task RenameOrCopyAsync(
        string fullSource,
        string fullTarget,
        Func<string, string, int>? renameUnix,
        CancellationToken cancellationToken,
        Func<string, FileStream>? createStream = null,
        Func<string, (long Device, long Inode)?>? readIdentity = null)
    {
        string? directory = null;
        if (!OperatingSystem.IsWindows() || renameUnix is not null)
        {
            directory = CreateOutputDirectory(fullTarget);
            // File.Move can copy directly over the target on EXDEV. Let rename decide across mounts and links.
            const int Exdev = 18;
            int error = (renameUnix ?? RenameUnix)(fullSource, fullTarget);
            if (error == 0)
            {
                return;
            }
            if (error != Exdev)
            {
                const int Eperm = 1;
                const int Eacces = 13;
                var message = $"Could not rename '{fullSource}' to '{fullTarget}' (native error {error}).";
                var cause = new Win32Exception(error);
                if (error is Eperm or Eacces)
                {
                    throw new UnauthorizedAccessException(message, cause);
                }
                throw new IOException(message, cause);
            }

            // Bind mounts can expose the same entry twice. Deleting the source would also delete the target.
            if (Path.GetFileName(fullSource) == Path.GetFileName(fullTarget))
            {
                readIdentity ??= RegularFileGuard.ReadUnixIdentity;
                if (readIdentity(Path.GetDirectoryName(fullSource)!) is { } parent && parent == readIdentity(directory))
                {
                    return;
                }
            }
        }

        // Open the source before creating a cross-drive Windows directory and deny writers until publication.
        await using (var input = new FileStream(
            fullSource,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan))
        {
            if (directory is null)
            {
                CreateOutputDirectory(fullTarget);
            }
            await PublishAsync(fullTarget, (stream, token) => input.CopyToAsync(stream, token),
                byteContract: false, createStream ?? (path => CreateTemporaryStream(path, input)), cancellationToken);
        }
        File.Delete(fullSource);
    }

    private static int RenameUnix(string source, string target) =>
        Rename(source, target) == 0 ? 0 : Marshal.GetLastPInvokeError();

    [LibraryImport("libc", EntryPoint = "rename", StringMarshalling = StringMarshalling.Utf8, SetLastError = true)]
    private static partial int Rename(string source, string target);

    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    // Per-call factories let tests inject stream faults without changing global state.
    internal static Task WriteBytesAsync(
        string path,
        ReadOnlyMemory<byte> bytes,
        Func<string, FileStream> createStream,
        CancellationToken cancellationToken = default)
    {
        return WriteOutputAsync(path, (stream, token) => stream.WriteAsync(bytes, token).AsTask(),
            byteContract: true, createStream, cancellationToken);
    }

    internal static Task WriteAsync(
        string path,
        Func<Stream, CancellationToken, Task> write,
        Func<string, FileStream> createStream,
        CancellationToken cancellationToken = default)
    {
        return WriteOutputAsync(path, write, byteContract: false, createStream, cancellationToken);
    }

    private static string CreateOutputDirectory(string fullPath)
    {
        var directory = Path.GetDirectoryName(fullPath) ?? throw new InvalidOperationException("Output path has no parent directory.");
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static FileStream CreateTemporaryStream(string temporaryPath) => CreateTemporaryStream(temporaryPath, null);

    private static FileStream CreateTemporaryStream(string temporaryPath, FileStream? source)
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Share = FileShare.None,
            BufferSize = 64 * 1024,
            Options = FileOptions.Asynchronous | FileOptions.WriteThrough,
        };
        if (source is not null && !OperatingSystem.IsWindows())
        {
            options.UnixCreateMode = CopyPermissions(File.GetUnixFileMode(source.SafeFileHandle));
        }
        return new FileStream(temporaryPath, options);
    }

    internal static UnixFileMode CopyPermissions(UnixFileMode mode) =>
        mode & ~(UnixFileMode.SetUser | UnixFileMode.SetGroup | UnixFileMode.StickyBit);

    private static async Task WriteOutputAsync(
        string path,
        Func<Stream, CancellationToken, Task> write,
        bool byteContract,
        Func<string, FileStream> createStream,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(write);
        var fullPath = Path.GetFullPath(path);
        CreateOutputDirectory(fullPath);
        await PublishAsync(fullPath, write, byteContract, createStream, cancellationToken).ConfigureAwait(false);
    }

    private static async Task PublishAsync(
        string fullPath,
        Func<Stream, CancellationToken, Task> write,
        bool byteContract,
        Func<string, FileStream> createStream,
        CancellationToken cancellationToken)
    {
        var temporaryPath = Path.Combine(Path.GetDirectoryName(fullPath)!, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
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
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        catch when (!byteContract)
        {
            if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            throw;
        }
        finally
        {
            if (byteContract && File.Exists(temporaryPath))
            {
                try { File.Delete(temporaryPath); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
