// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Nvt.Core.Files.Windows;
using Nvt.Core.Launcher.Transport;

namespace Nvt.Core.IO;

/// <summary>
/// Holds a verified Windows parent handle and an undeletable handle-relative
/// anchor so string-based staging cannot be redirected by rename or reparse.
/// </summary>
internal sealed class WindowsAtomicFileWriteScope : IAtomicFileWriteScopePlatform
{
    private const int SharingViolation = 32;
    private const int StatusReparsePointEncountered = unchecked((int)0xC000050B);
    private const uint DirectoryAccess = 0x000000A3;
    private const uint DeleteAccess = 0x00010000;
    private const uint SynchronizeAccess = 0x00100000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint FileShareDelete = 0x00000004;
    private const uint OpenExisting = 3;
    private const uint FileFlagOpenReparsePoint = 0x00200000;
    private const uint FileFlagBackupSemantics = 0x02000000;
    private const uint FileCreate = 2;
    private const uint FileSynchronousIoNonAlert = 0x00000020;
    private const uint FileNonDirectoryFile = 0x00000040;
    private const uint FileDeleteOnClose = 0x00001000;
    private readonly SafeFileHandle _anchorHandle;
    private readonly SafeFileHandle _directoryHandle;
    private readonly string _destinationPath;

    private WindowsAtomicFileWriteScope(
        string destinationPath,
        SafeFileHandle directoryHandle,
        SafeFileHandle anchorHandle)
    {
        _destinationPath = destinationPath;
        _directoryHandle = directoryHandle;
        _anchorHandle = anchorHandle;
    }

    internal static WindowsAtomicFileWriteScope Open(string destinationPath)
    {
        string fullPath = Path.GetFullPath(destinationPath);
        string? directoryPath = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrWhiteSpace(directoryPath))
        {
            throw new DirectoryNotFoundException(
                $"Local file target directory was not found: {directoryPath}");
        }

        SafeFileHandle directoryHandle = OpenDirectory(directoryPath);
        SafeFileHandle? anchorHandle = null;
        try
        {
            RequireExactDirectory(directoryHandle, directoryPath);
            anchorHandle = CreateAnchor(
                directoryHandle,
                AtomicFileWriteScope.SiblingName(Path.GetFileName(fullPath), AtomicFileWriteScope.LeaseSuffix));
            RequireExactDirectory(directoryHandle, directoryPath);
            return new WindowsAtomicFileWriteScope(
                fullPath,
                directoryHandle,
                anchorHandle);
        }
        catch
        {
            anchorHandle?.Dispose();
            directoryHandle.Dispose();
            throw;
        }
    }

    internal static bool HasExactDirectoryPath(string directoryPath)
    {
        using SafeFileHandle handle = OpenDirectory(directoryPath, desiredAccess: 0);
        try
        {
            RequireExactDirectory(handle, directoryPath);
            return true;
        }
        catch (IOException exception) when (exception.HResult == AtomicFileWriteScope.RedirectedHResult)
        {
            return false;
        }
    }

    public async ValueTask WriteAsync(
        ReadOnlyMemory<byte> bytes,
        bool? overwrite,
        Func<CancellationToken, ValueTask>? beforePublish,
        CancellationToken cancellationToken)
    {
        string directory = Path.GetDirectoryName(_destinationPath)!;
        RequireExactDirectory(_directoryHandle, directory);
        string tempPath = Path.Combine(
            directory,
            AtomicFileWriteScope.SiblingName(Path.GetFileName(_destinationPath), AtomicFileWriteScope.TemporarySuffix));
        try
        {
            await using (var stream = new FileStream(
                             tempPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 131_072,
                             FileOptions.Asynchronous |
                             FileOptions.SequentialScan |
                             FileOptions.WriteThrough))
            {
                await stream.WriteAsync(bytes, cancellationToken)
                    .ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                RandomAccess.FlushToDisk(stream.SafeFileHandle);
            }

            RequireExactDirectory(_directoryHandle, directory);
            if (beforePublish is not null)
            {
                await beforePublish(cancellationToken).ConfigureAwait(false);
                RequireExactDirectory(_directoryHandle, directory);
            }

            // An explicit overwrite choice adds the cancellation boundary; the two-argument write keeps its original promotion.
            if (overwrite.HasValue) { cancellationToken.ThrowIfCancellationRequested(); }
            if (overwrite == false || !File.Exists(_destinationPath))
            {
                // Create-only publish, and the first publish of a new name: both fail instead of replacing.
                File.Move(tempPath, _destinationPath, overwrite: false);
            }
            else
            {
                try
                {
                    File.Replace(tempPath, _destinationPath, destinationBackupFileName: null);
                }
                catch (IOException exception) when ((exception.HResult & 0xFFFF) == SharingViolation)
                {
                    throw new UnauthorizedAccessException(exception.Message, exception);
                }
            }
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            throw;
        }
    }

    public void Dispose()
    {
        _anchorHandle.Dispose();
        _directoryHandle.Dispose();
    }

    private static SafeFileHandle OpenDirectory(string directoryPath, uint desiredAccess = DirectoryAccess)
    {
        SafeFileHandle handle = WindowsStablePathCustody.NativeMethods.CreateFile(
            directoryPath,
            desiredAccess,
            FileShareRead | FileShareWrite | FileShareDelete,
            0,
            OpenExisting,
            FileFlagBackupSemantics | FileFlagOpenReparsePoint,
            0);
        if (!handle.IsInvalid)
        {
            return handle;
        }

        int nativeError = Marshal.GetLastPInvokeError();
        handle.Dispose();
        throw new IOException(
            $"Could not open local file directory '{directoryPath}' (native error {nativeError}).",
            new Win32Exception(nativeError));
    }

    private static SafeFileHandle CreateAnchor(
        SafeFileHandle directoryHandle,
        string fileName)
    {
        int status = WindowsFileHandles.CreateRelative(
            directoryHandle, fileName, DeleteAccess | SynchronizeAccess, FileShareRead | FileShareWrite,
            FileFlagOpenReparsePoint | FileDeleteOnClose | FileNonDirectoryFile | FileSynchronousIoNonAlert,
            FileCreate, out SafeFileHandle anchorHandle);
        if (status == 0 && !anchorHandle.IsInvalid)
        {
            return anchorHandle;
        }

        anchorHandle.Dispose();
        throw AnchorFailureForStatus(status);
    }

    internal static IOException AnchorFailureForStatus(int status)
    {
        string message = $"Could not anchor local file directory (NTSTATUS 0x{status:X8}).";
        return status == StatusReparsePointEncountered
            ? new IOException(message, AtomicFileWriteScope.RedirectedHResult)
            : new IOException(message, new Win32Exception(status switch
            {
                unchecked((int)0xC0000022) => 5,
                unchecked((int)0xC000007F) => 112,
                unchecked((int)0xC0000106) => 206,
                unchecked((int)0xC000003A) => 3,
                unchecked((int)0xC0000034) => 2,
                _ => 0,
            }));
    }

    private static void RequireExactDirectory(
        SafeFileHandle directoryHandle,
        string expectedPath)
    {
        if (!WindowsFileHandles.TryGetAttributes(directoryHandle, out FileAttributes attributes, out int error))
        {
            throw NativeInspectionFailure(expectedPath, error);
        }

        if ((attributes & FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException(
                "Local file target directories cannot be reparse points.",
                AtomicFileWriteScope.RedirectedHResult);
        }

        Span<char> buffer = stackalloc char[ManagedLifetimeNativePath.MaximumPathLength];
        uint length = ManagedLifetimeNativePath.ReadFinalPath(directoryHandle, buffer, 0);
        if (length is 0 || length >= ManagedLifetimeNativePath.MaximumPathLength)
        {
            throw NativeInspectionFailure(expectedPath, Marshal.GetLastPInvokeError());
        }

        string actualPath = NormalizeWindowsHandlePath(new string(buffer[..checked((int)length)]));
        if (!StringComparer.OrdinalIgnoreCase.Equals(
                Path.GetFullPath(expectedPath),
                Path.GetFullPath(actualPath)))
        {
            throw new IOException(
                "Local file target directory changed during secure open.",
                AtomicFileWriteScope.RedirectedHResult);
        }
    }

    private static string NormalizeWindowsHandlePath(string path)
    {
        const string uncPrefix = @"\\?\UNC\";
        const string devicePrefix = @"\\?\";
        return path.StartsWith(uncPrefix, StringComparison.OrdinalIgnoreCase)
            ? @"\\" + path[uncPrefix.Length..]
            : path.StartsWith(devicePrefix, StringComparison.OrdinalIgnoreCase)
                ? path[devicePrefix.Length..]
                : path;
    }

    private static IOException NativeInspectionFailure(string path, int nativeError)
    {
        return new IOException(
            $"Could not inspect local file directory '{path}' (native error {nativeError}).",
            new Win32Exception(nativeError));
    }
}
