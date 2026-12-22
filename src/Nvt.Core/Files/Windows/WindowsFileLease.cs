// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.Files.Windows;

/// <summary>Holds one file open for reading, and locks it and its ancestor folders until disposal.</summary>
/// <remarks>
/// While the lease is held, the file cannot be written, deleted or renamed, and no ancestor folder can be deleted or renamed.
/// Other files in those folders are not locked.
/// </remarks>
public sealed class WindowsFileLease : IDisposable
{
    private readonly WindowsStablePathCustody _custody;

    private WindowsFileLease(WindowsStablePathCustody custody, FileStream stream)
    {
        _custody = custody;
        Stream = stream;
    }

    /// <summary>Gets the read-only stream of the held file. The lease owns it.</summary>
    /// <remarks>Disposing only the stream does not release the locks.</remarks>
    public FileStream Stream { get; }

    /// <summary>Acquires a lease on an existing file on a local fixed drive.</summary>
    /// <param name="absolutePath">
    /// The fully qualified path of the file. UNC and device paths and alternate data streams are not accepted.
    /// </param>
    /// <returns>
    /// The lease, which the caller owns and must dispose. It is null if the path is not accepted, the file or a folder is
    /// missing, a level is a link or another reparse point, a level cannot be opened or is in use, or a path no longer names
    /// the opened item. It is always null on other platforms than Windows.
    /// </returns>
    /// <exception cref="IOException">
    /// The stream could not be created from the held file handle. Nothing stays locked.
    /// </exception>
    public static WindowsFileLease? TryAcquire(string absolutePath) => TryAcquire(absolutePath, testHook: null);

    internal static WindowsFileLease? TryAcquire(string absolutePath, Action<WindowsStableCustodyStage>? testHook)
    {
        WindowsStablePathCustody? custody = WindowsStablePathCustody.TryAcquireFile(absolutePath, testHook).Custody;
        if (custody is null)
        {
            return null;
        }
        try
        {
            return new(custody, custody.OpenReadOnlyFile(Path.GetFileName(Path.GetFullPath(absolutePath))));
        }
        catch
        {
            custody.Dispose();
            throw;
        }
    }

    /// <summary>Closes the stream and releases every lock. Later calls do nothing.</summary>
    public void Dispose()
    {
        Stream.Dispose();
        _custody.Dispose();
    }
}
