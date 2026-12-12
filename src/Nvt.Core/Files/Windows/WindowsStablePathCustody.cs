// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Nvt.Core.Files.Windows;

internal enum WindowsStableCustodyIssue
{
    None,
    InvalidPath,
    ReparsePoint,
    AccessDenied,
    Contended,
    Changed,
    Unavailable,
}
internal enum WindowsStableCustodyStage
{
    BeforeRootOpen,
    AfterMissingRootObservation,
    AfterTreeCaptured,
}
internal sealed record WindowsStableCustodyResult(
    WindowsStablePathCustody? Custody,
    WindowsStableCustodyIssue Issue,
    bool IsExactChildMissing = false)
{
    internal bool IsAcquired => Custody is not null && Issue == WindowsStableCustodyIssue.None;
    /// <summary>Names the failed open behind a failed acquisition, for diagnostics only.</summary>
    internal WindowsStableOpenFailure? OpenFailure { get; init; }
    internal static WindowsStableCustodyResult Failure(WindowsStableCustodyIssue issue)
    {
        return new(null, issue);
    }

    internal static WindowsStableCustodyResult MissingExactChild()
    {
        return new(
            Custody: null,
            Issue: WindowsStableCustodyIssue.Unavailable,
            IsExactChildMissing: true);
    }
}
/// <summary>
/// One failed no-follow open. RelativePath is relative to the operation root, with '/' separators. Status is the NTSTATUS
/// of the open, or the Win32 error of a CreateFile open or of the attribute query behind a failed type check. It is 0 when
/// an attribute query succeeded but named a reparse point or the wrong type.
/// </summary>
internal readonly record struct WindowsStableOpenFailure(string Step, string RelativePath, int Status)
{
    // Test and CI output prints this text, so it holds no machine path.
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Step} {RelativePath}: 0x{Status:X8}");
}
internal readonly record struct WindowsStableTreeLimits
{
    private readonly bool _isRecoverySkeleton;

    // Recovery's fixed empty-tree proofs admit no file and no byte. Product limits
    // continue to use the positive public-to-Core constructor and validation path.
    private WindowsStableTreeLimits(int maximumDirectories)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumDirectories);
        MaximumFiles = 0;
        MaximumDirectories = maximumDirectories;
        MaximumBytes = 0;
        _isRecoverySkeleton = true;
    }

    internal WindowsStableTreeLimits(int maximumFiles, int maximumDirectories, long maximumBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximumFiles);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumFiles);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumDirectories);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDirectories);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumBytes);
        MaximumFiles = maximumFiles;
        MaximumDirectories = maximumDirectories;
        MaximumBytes = maximumBytes;
    }

    internal int MaximumFiles { get; }
    internal int MaximumDirectories { get; }
    internal long MaximumBytes { get; }

    internal bool Allows(int files, int directories, long bytes)
    {
        return files >= 0 && directories >= 0 && bytes >= 0 &&
            files <= MaximumFiles && directories <= MaximumDirectories && bytes <= MaximumBytes;
    }

    internal void Validate()
    {
        if (_isRecoverySkeleton)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(MaximumDirectories);
            return;
        }
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumFiles);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumDirectories);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumBytes);
    }

    internal static WindowsStableTreeLimits ForInstalledVersion(
        int maximumFiles, int maximumDirectories, long maximumExpandedBytes, int maximumAdmissionBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumFiles);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumDirectories);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumExpandedBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumAdmissionBytes);
        return new(maximumFiles, maximumDirectories, checked(maximumExpandedBytes + maximumAdmissionBytes));
    }

    internal static WindowsStableTreeLimits ForRecoverySkeleton(int maximumDirectories) =>
        new(maximumDirectories);
}

/// <summary>Identifies a file on a Windows volume using the complete 128-bit file ID.</summary>
/// <param name="VolumeSerialNumber">Serial number of the containing volume.</param>
/// <param name="FileIdLow">Low 64 bits of the file ID.</param>
/// <param name="FileIdHigh">High 64 bits of the file ID.</param>
public readonly record struct WindowsStablePathIdentity(
    ulong VolumeSerialNumber,
    ulong FileIdLow,
    ulong FileIdHigh);

internal sealed record WindowsStableOwnedTreeSnapshot(
    IReadOnlyDictionary<string, WindowsStablePathIdentity> Files,
    IReadOnlyDictionary<string, WindowsStablePathIdentity> Directories);

/// <summary>Owns one no-follow Windows path binding until disposal.</summary>
public sealed partial class WindowsStablePathCustody : IDisposable
{
    private readonly Dictionary<string, HeldEntry> _files;
    internal static StringComparer PathComparer => OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    private readonly List<SafeFileHandle> _handles;
    private readonly List<(string Path, SafeFileHandle Handle)> _identities;
    private readonly Dictionary<string, string[]> _topology;
    private bool _disposed;
    private WindowsStablePathCustody(
        string rootPath,
        SafeFileHandle? rootDirectoryHandle,
        List<SafeFileHandle> handles,
        Dictionary<string, HeldEntry> files,
        List<(string Path, SafeFileHandle Handle)> identities,
        Dictionary<string, string[]> topology)
    {
        RootPath = rootPath;
        RootDirectoryHandle = rootDirectoryHandle;
        _handles = handles;
        _files = files;
        _identities = identities;
        _topology = topology;
    }
    internal string RootPath { get; }
    internal SafeFileHandle? RootDirectoryHandle { get; }
    internal bool HasSameRootIdentity(SafeFileHandle heldRoot)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(heldRoot);
        return RootDirectoryHandle is not null && !heldRoot.IsInvalid && !heldRoot.IsClosed &&
            IsSameIdentity(RootDirectoryHandle, heldRoot);
    }
    internal static WindowsStableCustodyResult TryAcquireFile(
        string absoluteFilePath,
        Action<WindowsStableCustodyStage>? testHook = null,
        CancellationToken cancellationToken = default)
    {
        return TryNormalizeAbsoluteLocalPath(absoluteFilePath, out string filePath) &&
               Path.GetDirectoryName(filePath) is not null
            ? TryAcquire(filePath, Path.GetFileName(filePath), AcquisitionKind.SingleFile, testHook,
                treeLimits: null, cancellationToken: cancellationToken)
            : WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.InvalidPath);
    }
    internal static WindowsStableCustodyResult TryAcquireImmutableTree(
        string absoluteRoot,
        WindowsStableTreeLimits limits,
        CancellationToken cancellationToken,
        Action<WindowsStableCustodyStage>? testHook = null)
    {
        limits.Validate();
        return TryNormalizeAbsoluteLocalPath(absoluteRoot, out string root)
            ? TryAcquire(root, relativeFileName: null, AcquisitionKind.ImmutableTree, testHook,
                limits, cancellationToken)
            : WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.InvalidPath);
    }
    internal static WindowsStableCustodyResult TryAcquireWritableParent(
        string absoluteParent,
        Action<WindowsStableCustodyStage>? testHook = null,
        CancellationToken cancellationToken = default)
    {
        return TryNormalizeAbsoluteLocalPath(absoluteParent, out string parent)
            ? TryAcquire(parent, relativeFileName: null, AcquisitionKind.WritableParent, testHook,
                treeLimits: null, cancellationToken: cancellationToken)
            : WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.InvalidPath);
    }
    internal static WindowsStableCustodyResult TryAcquirePromotableTree(
        string absoluteRoot,
        WindowsStableTreeLimits limits,
        CancellationToken cancellationToken,
        Action<WindowsStableCustodyStage>? testHook = null)
    {
        limits.Validate();
        return TryNormalizeAbsoluteLocalPath(absoluteRoot, out string root)
            ? TryAcquire(root, relativeFileName: null, AcquisitionKind.PromotableTree, testHook,
                limits, cancellationToken)
            : WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.InvalidPath);
    }

    internal string GetAbsoluteFilePath(string relativePath)
    {
        ThrowIfDisposed();
        string normalized = NormalizeRelativeFile(relativePath);
        return _files.TryGetValue(normalized, out HeldEntry? entry)
            ? entry.AbsolutePath
            : throw new FileNotFoundException("The file is not part of the held tree.", relativePath);
    }
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification =
        "The duplicated handle transfers to FileStream; construction failures dispose it locally.")]
    internal FileStream OpenReadOnlyFile(string relativePath)
    {
        ThrowIfDisposed();
        string normalized = NormalizeRelativeFile(relativePath);
        if (!_files.TryGetValue(normalized, out HeldEntry? entry))
        {
            throw new FileNotFoundException("The file is not part of the held tree.", relativePath);
        }
        SafeFileHandle duplicate = Duplicate(entry.Handle);
        try
        {
            var stream = new FileStream(duplicate, FileAccess.Read, bufferSize: 4096, isAsync: false);
            duplicate = null!;
            return stream;
        }
        finally
        {
            duplicate?.Dispose();
        }
    }

    internal bool RevalidateClosedTree()
    {
        ThrowIfDisposed();
        try
        {
            if (!RevalidateIdentities(_identities))
            {
                return false;
            }
            foreach ((string directory, string[] expected) in _topology)
            {
                if (!TryEnumerateChildNames(directory, expected.Length + 1, out string[] actual) ||
                    !expected.SequenceEqual(actual, StringComparer.Ordinal))
                {
                    return false;
                }
            }
            return true;
        }
        catch (Exception exception) when (exception is
            IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    /// Duplicates the already captured handles into independently owned custody without
    /// reacquiring custody by path or changing the original sharing contract. Closed-tree
    /// topology is still revalidated read-only under the retained identities.
    /// </summary>
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification =
        "Every duplicate transfers to the returned custody or is disposed before failure returns.")]
    internal WindowsStableCustodyResult TryClone(
        Action<int>? afterHandleDuplicated = null,
        CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.Unavailable);
        }
        if (!RevalidateClosedTree())
        {
            return WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.Changed);
        }

        var duplicates = new List<SafeFileHandle>(_handles.Count);
        WindowsStablePathCustody? clone = null;
        bool ownershipTransferred = false;
        try
        {
            var handleMap = new Dictionary<SafeFileHandle, SafeFileHandle>(
                ReferenceEqualityComparer.Instance);
            foreach (SafeFileHandle source in _handles)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (source.IsInvalid || source.IsClosed || handleMap.ContainsKey(source))
                {
                    throw new InvalidDataException("Stable custody handle inventory is invalid.");
                }
                SafeFileHandle duplicate = Duplicate(source);
                duplicates.Add(duplicate);
                handleMap.Add(source, duplicate);
                afterHandleDuplicated?.Invoke(duplicates.Count);
                cancellationToken.ThrowIfCancellationRequested();
            }

            SafeFileHandle? rootDirectoryHandle = RootDirectoryHandle is null
                ? null
                : handleMap.TryGetValue(RootDirectoryHandle, out SafeFileHandle? rootDuplicate)
                    ? rootDuplicate
                    : throw new InvalidDataException("Stable root custody is not in its inventory.");
            var files = new Dictionary<string, HeldEntry>(PathComparer);
            foreach ((string relative, HeldEntry entry) in _files)
            {
                if (!handleMap.TryGetValue(entry.Handle, out SafeFileHandle? duplicate))
                {
                    throw new InvalidDataException("Stable file custody is not in its inventory.");
                }
                files.Add(relative, new(entry.AbsolutePath, duplicate));
            }
            var identities = new List<(string Path, SafeFileHandle Handle)>(_identities.Count);
            foreach ((string path, SafeFileHandle handle) in _identities)
            {
                if (!handleMap.TryGetValue(handle, out SafeFileHandle? duplicate))
                {
                    throw new InvalidDataException("Stable identity custody is not in its inventory.");
                }
                identities.Add((path, duplicate));
            }
            var topology = new Dictionary<string, string[]>(PathComparer);
            foreach ((string path, string[] children) in _topology)
            {
                topology.Add(path, [.. children]);
            }

            clone = new WindowsStablePathCustody(
                RootPath,
                rootDirectoryHandle,
                duplicates,
                files,
                identities,
                topology);
            if (!clone.RevalidateClosedTree())
            {
                return WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.Changed);
            }
            ownershipTransferred = true;
            return new(clone, WindowsStableCustodyIssue.None);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is
            IOException or InvalidDataException or UnauthorizedAccessException or
            NotSupportedException)
        {
            return WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.Unavailable);
        }
        finally
        {
            if (!ownershipTransferred)
            {
                if (clone is not null)
                {
                    clone.Dispose();
                }
                else
                {
                    DisposeHandles(duplicates);
                }
            }
        }
    }

    void IDisposable.Dispose() => Dispose();

    internal void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        DisposeHandles(_handles);
    }

    private static WindowsStableCustodyResult TryAcquire(
        string rootPath,
        string? relativeFileName,
        AcquisitionKind kind,
        Action<WindowsStableCustodyStage>? testHook,
        WindowsStableTreeLimits? treeLimits,
        CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
        {
            return WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.Unavailable);
        }
        using var observation = new OpenFailureObservation(rootPath);
        WindowsStableCustodyResult acquired =
            TryAcquireWindows(rootPath, relativeFileName, kind, testHook, treeLimits, cancellationToken);
        return acquired.IsAcquired || observation.Failure is not { } failure
            ? acquired
            : acquired with { OpenFailure = failure };
    }

    private static partial WindowsStableCustodyResult TryAcquireWindows(
        string rootPath,
        string? relativeFileName,
        AcquisitionKind kind,
        Action<WindowsStableCustodyStage>? testHook,
        WindowsStableTreeLimits? treeLimits,
        CancellationToken cancellationToken);

    private static WindowsStableCustodyIssue OpenAncestorChain(
        string volumeRoot,
        string parentPath,
        List<SafeFileHandle> handles,
        List<(string Path, SafeFileHandle Handle)> identities,
        out SafeFileHandle? parentHandle)
    {
        parentHandle = null;
        SafeFileHandle volume = NativeMethods.CreateFile(
            volumeRoot,
            NativeMethods.ReadAttributes | NativeMethods.Synchronize,
            NativeMethods.ShareRead | NativeMethods.ShareWrite,
            0,
            NativeMethods.OpenExisting,
            NativeMethods.BackupSemantics | NativeMethods.OpenReparsePoint,
            0);
        if (volume.IsInvalid)
        {
            int error = Marshal.GetLastPInvokeError();
            volume.Dispose();
            OpenFailureObservation.Record("Open", volumeRoot, error);
            return MapWin32Error(error);
        }
        if (!HasExpectedType(volume, directory: true))
        {
            OpenFailureObservation.RecordTypeCheck(volumeRoot);
            volume.Dispose();
            return WindowsStableCustodyIssue.ReparsePoint;
        }
        handles.Add(volume);
        identities.Add((volumeRoot, volume));
        parentHandle = volume;

        string relative = Path.GetRelativePath(volumeRoot, parentPath);
        if (relative == ".")
        {
            return WindowsStableCustodyIssue.None;
        }
        string current = volumeRoot;
        foreach (string component in relative.Split(Path.DirectorySeparatorChar))
        {
            int status = OpenRelative(
                parentHandle,
                component,
                directory: true,
                writableParent: false,
                allowWriteShare: true,
                allowDeleteShare: false,
                requestDeleteAccess: false,
                out SafeFileHandle handle);
            if (status != NativeMethods.StatusSuccess)
            {
                handle.Dispose();
                OpenFailureObservation.Record("Open", Path.Combine(current, component), status);
                return MapStatus(status);
            }
            if (!HasExpectedType(handle, directory: true))
            {
                OpenFailureObservation.RecordTypeCheck(Path.Combine(current, component));
                handle.Dispose();
                return WindowsStableCustodyIssue.ReparsePoint;
            }
            current = Path.Combine(current, component);
            handles.Add(handle);
            identities.Add((current, handle));
            parentHandle = handle;
        }
        return WindowsStableCustodyIssue.None;
    }

    private static WindowsStableCustodyIssue CaptureTree(
        string rootPath,
        SafeFileHandle rootHandle,
        List<SafeFileHandle> handles,
        Dictionary<string, HeldEntry> files,
        List<(string Path, SafeFileHandle Handle)> identities,
        Dictionary<string, string[]> topology,
        WindowsStableTreeLimits limits,
        bool deleteCapable,
        CancellationToken cancellationToken)
    {
        return CaptureTree(
            rootPath,
            rootHandle,
            handles,
            files,
            identities,
            topology,
            limits,
            allowDeleteShare: deleteCapable,
            requestDeleteAccess: deleteCapable,
            cancellationToken);
    }

    private static WindowsStableCustodyIssue CaptureTree(
        string rootPath,
        SafeFileHandle rootHandle,
        List<SafeFileHandle> handles,
        Dictionary<string, HeldEntry> files,
        List<(string Path, SafeFileHandle Handle)> identities,
        Dictionary<string, string[]> topology,
        WindowsStableTreeLimits limits,
        bool allowDeleteShare,
        bool requestDeleteAccess,
        CancellationToken cancellationToken)
    {
        var capture = new TreeCaptureContext(rootPath, files, limits, allowDeleteShare, requestDeleteAccess);
        capture.Pending.Enqueue((rootPath, rootHandle));
        while (capture.Pending.TryDequeue(out (string Path, SafeFileHandle Handle) directory))
        {
            cancellationToken.ThrowIfCancellationRequested();
            int maximumChildren = checked(limits.MaximumFiles - capture.Files.Count +
                limits.MaximumDirectories - capture.DirectoryCount + 1);
            if (!TryEnumerateChildNames(directory.Path, maximumChildren, out string[] first))
            {
                return WindowsStableCustodyIssue.Unavailable;
            }
            foreach (string name in first)
            {
                cancellationToken.ThrowIfCancellationRequested();
                WindowsStableCustodyIssue issue = OpenCapturedChild(directory, name, capture,
                    out SafeFileHandle? child, out (string Path, bool IsDirectory) entry);
                if (issue != WindowsStableCustodyIssue.None || child is null)
                {
                    child?.Dispose();
                    return issue;
                }
                if (!HasExpectedType(child, entry.IsDirectory))
                {
                    OpenFailureObservation.RecordTypeCheck(entry.Path);
                    child.Dispose();
                    return WindowsStableCustodyIssue.ReparsePoint;
                }
                handles.Add(child);
                identities.Add((entry.Path, child));
                issue = RecordCapturedChild(capture, entry, child);
                if (issue != WindowsStableCustodyIssue.None)
                {
                    return issue;
                }
            }
            if (!TryEnumerateChildNames(directory.Path, first.Length + 1, out string[] second) ||
                !first.SequenceEqual(second, StringComparer.Ordinal))
            {
                return WindowsStableCustodyIssue.Changed;
            }
            topology.Add(directory.Path, second);
        }
        return WindowsStableCustodyIssue.None;
    }

    private sealed class TreeCaptureContext(
        string rootPath,
        Dictionary<string, HeldEntry> files,
        WindowsStableTreeLimits limits,
        bool allowDeleteShare,
        bool requestDeleteAccess)
    {
        internal readonly string RootPath = rootPath;
        internal readonly Dictionary<string, HeldEntry> Files = files;
        internal readonly WindowsStableTreeLimits Limits = limits;
        internal readonly bool AllowDeleteShare = allowDeleteShare;
        internal readonly bool RequestDeleteAccess = requestDeleteAccess;
        internal readonly Queue<(string Path, SafeFileHandle Handle)> Pending = new();
        internal int DirectoryCount;
        internal long TotalBytes;
    }

    private static WindowsStableCustodyIssue OpenCapturedChild(
        (string Path, SafeFileHandle Handle) directory,
        string name,
        TreeCaptureContext capture,
        out SafeFileHandle? child,
        out (string Path, bool IsDirectory) entry)
    {
        string absolute = Path.Combine(directory.Path, name);
        FileAttributes attributes = File.GetAttributes(absolute);
        bool isDirectory = (attributes & FileAttributes.Directory) != 0;
        entry = (absolute, isDirectory);
        if ((attributes & FileAttributes.ReparsePoint) != 0)
        {
            child = null;
            OpenFailureObservation.Record("ReparseAttribute", absolute, 0);
            return WindowsStableCustodyIssue.ReparsePoint;
        }
        int status = OpenRelative(
            directory.Handle,
            name,
            isDirectory,
            writableParent: false,
            allowWriteShare: false,
            capture.AllowDeleteShare,
            capture.RequestDeleteAccess,
            out child);
        if (status == NativeMethods.StatusSuccess)
        {
            return WindowsStableCustodyIssue.None;
        }
        OpenFailureObservation.Record("Open", absolute, status);
        return MapStatus(status);
    }

    private static WindowsStableCustodyIssue RecordCapturedChild(
        TreeCaptureContext capture,
        (string Path, bool IsDirectory) entry,
        SafeFileHandle child)
    {
        if (entry.IsDirectory)
        {
            if (++capture.DirectoryCount > capture.Limits.MaximumDirectories)
            {
                return WindowsStableCustodyIssue.Unavailable;
            }
            capture.Pending.Enqueue((entry.Path, child));
        }
        else
        {
            if (capture.Files.Count >= capture.Limits.MaximumFiles)
            {
                return WindowsStableCustodyIssue.Unavailable;
            }
            long length = RandomAccess.GetLength(child);
            if (length < 0 ||
                capture.TotalBytes > capture.Limits.MaximumBytes - length)
            {
                return WindowsStableCustodyIssue.Unavailable;
            }
            capture.TotalBytes += length;
            string relative = NormalizeRelativeFile(Path.GetRelativePath(capture.RootPath, entry.Path));
            if (!capture.Files.TryAdd(relative, new(entry.Path, child)))
            {
                return WindowsStableCustodyIssue.Changed;
            }
        }
        return WindowsStableCustodyIssue.None;
    }

    internal static bool TryEnumerateChildNames(
        string directory,
        int maximumCount,
        out string[] names)
    {
        var captured = new List<string>(Math.Min(maximumCount, 256));
        foreach (string path in Directory.EnumerateFileSystemEntries(directory))
        {
            if (captured.Count >= maximumCount)
            {
                names = [];
                return false;
            }
            captured.Add(Path.GetFileName(path) ?? string.Empty);
        }
        captured.Sort(StringComparer.Ordinal);
        names = [.. captured];
        return true;
    }

    private static bool TryNormalizeAbsoluteLocalPath(string path, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) ||
            path.StartsWith("\\\\", StringComparison.Ordinal) ||
            path.StartsWith("\\\\?\\", StringComparison.Ordinal) ||
            path.StartsWith("\\??\\", StringComparison.Ordinal))
        {
            return false;
        }
        try
        {
            normalized = Path.GetFullPath(path);
            string? root = Path.GetPathRoot(normalized);
            if (root is null ||
                PathComparer.Equals(
                    Path.TrimEndingDirectorySeparator(normalized),
                    Path.TrimEndingDirectorySeparator(root)))
            {
                normalized = string.Empty;
                return false;
            }
            if (OperatingSystem.IsWindows())
            {
                if (normalized.AsSpan(2).Contains(':') || new DriveInfo(root).DriveType != DriveType.Fixed)
                {
                    normalized = string.Empty;
                    return false;
                }
            }
            return true;
        }
        catch (Exception exception) when (exception is
            ArgumentException or IOException or NotSupportedException or UnauthorizedAccessException)
        {
            normalized = string.Empty;
            return false;
        }
    }

    private static string NormalizeRelativeFile(string relativePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relativePath);
        string value = relativePath.Replace('\\', '/');
        return Path.IsPathFullyQualified(relativePath) || value.StartsWith('/') ||
               value.Split('/').Any(static component =>
                   component.Length == 0 || component is "." or ".." || component.Contains(':', StringComparison.Ordinal))
            ? throw new ArgumentException(
                "A normalized relative file path is required.",
                nameof(relativePath))
            : value;
    }

    internal static bool IsSingleComponent(string value)
    {
        return !string.IsNullOrWhiteSpace(value) &&
            string.Equals(value, Path.GetFileName(value), StringComparison.Ordinal) &&
            value.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
    }

    internal static WindowsStableCustodyIssue MapStatus(int status)
    {
        return status switch
        {
            NativeMethods.StatusAccessDenied => WindowsStableCustodyIssue.AccessDenied,
            NativeMethods.StatusSharingViolation => WindowsStableCustodyIssue.Contended,
            NativeMethods.StatusObjectNameCollision or NativeMethods.StatusDeletePending =>
                WindowsStableCustodyIssue.Changed,
            NativeMethods.StatusReparsePointEncountered or
            NativeMethods.StatusNotADirectory or
            NativeMethods.StatusFileIsADirectory => WindowsStableCustodyIssue.ReparsePoint,
            NativeMethods.StatusObjectNameInvalid => WindowsStableCustodyIssue.InvalidPath,
            NativeMethods.StatusObjectNameNotFound or NativeMethods.StatusObjectPathNotFound =>
                WindowsStableCustodyIssue.Unavailable,
            _ => WindowsStableCustodyIssue.Unavailable,
        };
    }

    internal static bool IsExactChildMissingStatus(int status)
    {
        return status is NativeMethods.StatusObjectNameNotFound or
            NativeMethods.StatusObjectPathNotFound;
    }

    private static WindowsStableCustodyIssue MapWin32Error(int error)
    {
        return error switch
        {
            NativeMethods.ErrorAccessDenied => WindowsStableCustodyIssue.AccessDenied,
            NativeMethods.ErrorSharingViolation => WindowsStableCustodyIssue.Contended,
            NativeMethods.ErrorFileNotFound or NativeMethods.ErrorPathNotFound =>
                WindowsStableCustodyIssue.Unavailable,
            _ => WindowsStableCustodyIssue.Unavailable,
        };
    }

    private static void DisposeHandles(IEnumerable<SafeFileHandle> handles)
    {
        foreach (SafeFileHandle handle in handles.Reverse())
        {
            handle.Dispose();
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private sealed record HeldEntry(string AbsolutePath, SafeFileHandle Handle);

    private enum AcquisitionKind
    {
        SingleFile,
        ImmutableTree,
        WritableParent,
        PromotableTree,
    }
}
