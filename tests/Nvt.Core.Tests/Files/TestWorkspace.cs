// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.Tests.Files;

/// <summary>Owns a unique temporary fixture for Files tests.</summary>
internal sealed class TestWorkspace : IDisposable
{
    internal TestWorkspace()
    {
        Root = Path.Combine(Path.GetTempPath(), $"nvt-core-files-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(Root);
    }

    internal string Root { get; }

    internal string PathFor(string relativePath)
    {
        ArgumentNullException.ThrowIfNull(relativePath);
        return Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
    }

    internal string Write(string relativePath, byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        string path = PathFor(relativePath);
        string? directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            _ = Directory.CreateDirectory(directory);
        }

        File.WriteAllBytes(path, bytes);
        return path;
    }

    /// <summary>Deletes the fixture, retrying Windows sharing failures for at most 450 ms.</summary>
    public void Dispose()
    {
        long retryDeadline = Environment.TickCount64 + 450;
        while (Directory.Exists(Root))
        {
            try
            {
                Directory.Delete(Root, recursive: true);
                return;
            }
            catch (IOException) when (OperatingSystem.IsWindows() && Environment.TickCount64 < retryDeadline)
            {
            }
            catch (UnauthorizedAccessException) when (OperatingSystem.IsWindows() && Environment.TickCount64 < retryDeadline)
            {
            }

            long remainingMilliseconds = retryDeadline - Environment.TickCount64;
            if (remainingMilliseconds > 0)
            {
                Thread.Sleep((int)Math.Min(50, remainingMilliseconds));
            }
        }
    }
}

// These fixture operations retain FileShare.Read; TestFiles.WriteAllBytes requires exclusive sharing.
internal static class FixtureFiles
{
    internal static void WriteBytes(string path, ReadOnlySpan<byte> bytes)
    {
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        stream.Write(bytes);
    }

    internal static string ReadFixtureText(string path)
    {
        using var reader = new StreamReader(path);
        return reader.ReadToEnd();
    }

    internal static async Task<string> ReadFixtureTextAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
    }

    internal static byte[] ReadBytes(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }

    internal static async Task<byte[]> ReadBytesAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var bytes = new MemoryStream();
        await stream.CopyToAsync(bytes, cancellationToken).ConfigureAwait(false);
        return bytes.ToArray();
    }

    internal static void WriteText(string path, string text)
    {
        using var writer = new StreamWriter(path, append: false);
        writer.Write(text);
    }

    internal static async Task WriteTextAsync(string path, string text, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read,
            bufferSize: 4096, FileOptions.Asynchronous);
        await using var writer = new StreamWriter(stream);
        await writer.WriteAsync(text.AsMemory(), cancellationToken).ConfigureAwait(false);
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    internal static async Task WriteBytesAsync(string path, byte[] bytes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read,
            bufferSize: 4096, FileOptions.Asynchronous);
        await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
    }
}
