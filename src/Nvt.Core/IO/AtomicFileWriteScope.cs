// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.IO;

/// <summary>
/// Holds one verified, existing parent directory of a destination file while bytes are published through a sibling temporary file.
/// </summary>
/// <remarks>
/// <para>
/// The scope never creates the parent directory. On Windows it holds a directory handle and an undeletable anchor file.
/// On Linux and macOS it holds a directory descriptor. Both refuse a parent that is a reparse point or a symbolic link, or that
/// moves to another path while the scope is open.
/// </para>
/// <para>
/// A redirected parent fails with an <see cref="IOException"/> whose <see cref="Exception.HResult"/> is <c>0x8007112B</c>
/// (ERROR_REPARSE_POINT_ENCOUNTERED) on Windows. The sibling files are named <c>.{name}.{guid:N}.tmp</c> and
/// <c>.{name}.{guid:N}.lease</c>, so a stopped process can leave them beside the destination.
/// </para>
/// <para>
/// This class is not an ordinary-output helper. <see cref="AtomicOutput"/> remains the API for output that may create its parent.
/// </para>
/// </remarks>
public sealed class AtomicFileWriteScope : IDisposable
{
    internal const string TemporarySuffix = ".tmp";
    internal const string LeaseSuffix = ".lease";
    internal const int RedirectedHResult = unchecked((int)0x8007112B);

    private readonly IAtomicFileWriteScopePlatform _platform;
    private bool _disposed;

    private AtomicFileWriteScope(IAtomicFileWriteScopePlatform platform)
    {
        _platform = platform;
    }

    /// <summary>Opens a scope on the existing parent directory of a destination path.</summary>
    /// <param name="destinationPath">The destination file path. Its parent directory must exist.</param>
    /// <returns>A scope that the caller disposes.</returns>
    /// <exception cref="ArgumentException"><paramref name="destinationPath"/> is blank.</exception>
    /// <exception cref="DirectoryNotFoundException">The path has no parent directory.</exception>
    /// <exception cref="IOException">The parent is missing, cannot be opened, or is a redirect.</exception>
    /// <exception cref="UnauthorizedAccessException">On Linux and macOS, a component of the parent path is a symbolic link, or access is denied.</exception>
    /// <exception cref="PlatformNotSupportedException">The platform is not Windows, Linux or macOS.</exception>
    public static AtomicFileWriteScope Open(string destinationPath)
    {
        return new(OpenPlatform(destinationPath));
    }

    internal static IAtomicFileWriteScopePlatform OpenPlatform(string destinationPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        return OperatingSystem.IsWindows()
            ? WindowsAtomicFileWriteScope.Open(destinationPath)
            : OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()
                ? UnixAtomicFileWriteScope.Open(destinationPath)
                : throw new PlatformNotSupportedException(
                    "Atomic file write scopes require Windows, Linux, or macOS filesystem primitives.");
    }

    /// <summary>Asks whether an existing directory is at exactly this path, without creating any file.</summary>
    /// <param name="directoryPath">The directory path to check.</param>
    /// <returns><see langword="true"/> when the directory exists and no component of the path is a redirect; <see langword="false"/> when the path is redirected.</returns>
    /// <exception cref="IOException">The directory is missing or cannot be inspected.</exception>
    /// <exception cref="PlatformNotSupportedException">The platform is not Windows, Linux or macOS.</exception>
    public static bool HasExactDirectoryPath(string directoryPath)
    {
        return OperatingSystem.IsWindows()
            ? WindowsAtomicFileWriteScope.HasExactDirectoryPath(directoryPath)
            : OperatingSystem.IsLinux() || OperatingSystem.IsMacOS()
                ? UnixAtomicFileWriteScope.HasExactDirectoryPath(directoryPath)
                : throw new PlatformNotSupportedException(
                    "Atomic file write scopes require Windows, Linux, or macOS filesystem primitives.");
    }

    /// <summary>Writes the bytes to a sibling temporary file, flushes them to disk, and replaces the destination.</summary>
    /// <param name="bytes">The bytes to publish without transformation.</param>
    /// <param name="cancellationToken">Cancels the write and flush. It is not checked again before the replace.</param>
    /// <returns>A task that completes when the destination holds the bytes.</returns>
    /// <exception cref="IOException">The parent changed or was redirected, or the write failed. The temporary file is removed.</exception>
    /// <exception cref="ObjectDisposedException">The scope is disposed.</exception>
    public ValueTask WriteAsync(ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _platform.WriteAsync(bytes, overwrite: null, beforePublish: null, cancellationToken);
    }

    /// <summary>Writes the bytes to a sibling temporary file, flushes them to disk, and publishes it as the destination.</summary>
    /// <param name="bytes">The bytes to publish without transformation.</param>
    /// <param name="overwrite">
    /// <see langword="true"/> replaces an existing destination. <see langword="false"/> publishes only if the destination is absent
    /// at the commit boundary and fails with an <see cref="IOException"/> otherwise.
    /// </param>
    /// <param name="cancellationToken">Cancels the write and flush, and is checked once more before the publish.</param>
    /// <returns>A task that completes when the destination holds the bytes.</returns>
    /// <exception cref="IOException">The parent changed or was redirected, the destination exists in create-only mode, or the write failed.</exception>
    /// <exception cref="OperationCanceledException">The token was cancelled before the publish. The destination is unchanged.</exception>
    /// <exception cref="ObjectDisposedException">The scope is disposed.</exception>
    public ValueTask WriteAsync(ReadOnlyMemory<byte> bytes, bool overwrite, CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _platform.WriteAsync(bytes, overwrite, beforePublish: null, cancellationToken);
    }

    /// <summary>Releases the held directory authority.</summary>
    public void Dispose()
    {
        _disposed = true;
        _platform.Dispose();
    }

    internal static string SiblingName(string destinationName, string suffix)
    {
        return $".{destinationName}.{Guid.NewGuid():N}{suffix}";
    }
}

// One shape for both platform implementations. The optional callback is a test seam that runs after the flush and before the publish.
internal interface IAtomicFileWriteScopePlatform : IDisposable
{
    ValueTask WriteAsync(
        ReadOnlyMemory<byte> bytes,
        bool? overwrite,
        Func<CancellationToken, ValueTask>? beforePublish,
        CancellationToken cancellationToken);
}
