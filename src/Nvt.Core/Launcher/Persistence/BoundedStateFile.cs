// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Files;

namespace Nvt.Core.Launcher.Persistence;

internal static class BoundedStateFile
{
    internal static async ValueTask<byte[]?> ReadAsync(
        string path, int maximumBytes, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumBytes, 1);
        if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
        {
            return null;
        }

        return (await ReadFileAsync(path, maximumBytes, cancellationToken).ConfigureAwait(false))?.Bytes;
    }

    // A rejected length has no bytes or hash. Null means the file changed while being read.
    internal static async ValueTask<BoundedReadResult?> ReadFileAsync(string path, int maximumBytes, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
        long admittedLength = stream.Length;
        return admittedLength is < 1 || admittedLength > maximumBytes
            ? new(admittedLength, null, null)
            : await ReadContentAsync(stream, admittedLength, cancellationToken).ConfigureAwait(false);
    }

    internal static async ValueTask<BoundedReadResult?> ReadContentAsync(
        Stream stream, long admittedLength, CancellationToken cancellationToken)
    {
        try
        {
            return await BoundedFileReader.ReadAndHashAsync(
                stream, admittedLength, FileCaptureMode.CaptureBytes, cancellationToken).ConfigureAwait(false);
        }
        catch (FileChangedDuringReadException exception) when (exception.ChangeKind == FileChangeKind.ShortRead)
        {
            // ReadExactlyAsync in the source throws this type when content ends prematurely.
            throw new EndOfStreamException("Unable to read beyond the end of the stream.");
        }
        catch (FileChangedDuringReadException)
        {
            return null;
        }
    }
}
