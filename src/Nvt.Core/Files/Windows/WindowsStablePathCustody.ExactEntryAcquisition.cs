// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Microsoft.Win32.SafeHandles;

namespace Nvt.Core.Files.Windows;

internal sealed partial class WindowsStablePathCustody
{
    private static WindowsStableCustodyResult AcquireExactEntry(
        string volumeRoot,
        string parent,
        Func<ExactEntryAcquisition, SafeFileHandle, WindowsStableCustodyResult> capture,
        CancellationToken cancellationToken)
    {
        var handles = new List<SafeFileHandle>();
        bool ownershipTransferred = false;
        var files = new Dictionary<string, HeldEntry>(PathComparer);
        var topology = new Dictionary<string, string[]>(PathComparer);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var identities = new List<(string Path, SafeFileHandle Handle)>();
            WindowsStableCustodyIssue ancestorIssue = OpenAncestorChain(
                volumeRoot, parent, handles, identities, out SafeFileHandle? parentHandle);
            if (ancestorIssue != WindowsStableCustodyIssue.None || parentHandle is null)
            {
                DisposeHandles(handles);
                return WindowsStableCustodyResult.Failure(ancestorIssue);
            }
            var acquisition = new ExactEntryAcquisition(handles, files, identities, topology);
            WindowsStableCustodyResult result = capture(acquisition, parentHandle);
            ownershipTransferred = result.IsAcquired;
            return result;
        }
        catch (OperationCanceledException)
        {
            DisposeHandles(handles);
            throw;
        }
        catch (UnauthorizedAccessException)
        {
            DisposeHandles(handles);
            return WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.AccessDenied);
        }
        catch (Exception exception) when (exception is IOException or NotSupportedException)
        {
            DisposeHandles(handles);
            return WindowsStableCustodyResult.Failure(WindowsStableCustodyIssue.Unavailable);
        }
        finally
        {
            if (!ownershipTransferred)
            {
                DisposeHandles(handles);
            }
        }
    }

    private static WindowsStableCustodyResult CaptureExactFile(
        string filePath, string parent, ExactEntryAcquisition acquisition, SafeFileHandle parentHandle)
    {
        string name = Path.GetFileName(filePath);
        int status = OpenRelative(
            parentHandle, name, directory: false, writableParent: false,
            allowWriteShare: false, allowDeleteShare: true, requestDeleteAccess: false,
            out SafeFileHandle fileHandle);
        if (IsExactChildMissingStatus(status))
        {
            fileHandle.Dispose();
            DisposeHandles(acquisition.Handles);
            return WindowsStableCustodyResult.MissingExactChild();
        }
        if (status != NativeMethods.StatusSuccess || !HasExpectedType(fileHandle, directory: false))
        {
            fileHandle.Dispose();
            DisposeHandles(acquisition.Handles);
            return WindowsStableCustodyResult.Failure(status == NativeMethods.StatusSuccess
                ? WindowsStableCustodyIssue.ReparsePoint : MapStatus(status));
        }
        acquisition.Handles.Add(fileHandle);
        acquisition.Identities.Add((filePath, fileHandle));
        acquisition.Files.Add(name, new(filePath, fileHandle));
        acquisition.Topology.Add(parent, [name]);
        return CompleteExactEntryAcquisition(acquisition, parent, parentHandle, WindowsStableCustodyIssue.None);
    }

    private static WindowsStableCustodyResult CaptureExactTree(
        string root, WindowsStableTreeLimits limits, ExactEntryAcquisition acquisition,
        SafeFileHandle parentHandle, CancellationToken cancellationToken)
    {
        int status = OpenRelative(
            parentHandle, Path.GetFileName(root), directory: true, writableParent: false,
            allowWriteShare: false, allowDeleteShare: true, requestDeleteAccess: false,
            out SafeFileHandle rootHandle);
        if (status != NativeMethods.StatusSuccess || !HasExpectedType(rootHandle, directory: true))
        {
            rootHandle.Dispose();
            DisposeHandles(acquisition.Handles);
            return WindowsStableCustodyResult.Failure(status == NativeMethods.StatusSuccess
                ? WindowsStableCustodyIssue.ReparsePoint : MapStatus(status));
        }
        acquisition.Handles.Add(rootHandle);
        acquisition.Identities.Add((root, rootHandle));
        WindowsStableCustodyIssue captured = CaptureTree(
            root, rootHandle, acquisition.Handles, acquisition.Files, acquisition.Identities,
            acquisition.Topology, limits, allowDeleteShare: true, requestDeleteAccess: false, cancellationToken);
        return CompleteExactEntryAcquisition(acquisition, root, rootHandle, captured);
    }

    private static WindowsStableCustodyResult CompleteExactEntryAcquisition(
        ExactEntryAcquisition acquisition, string root, SafeFileHandle rootHandle, WindowsStableCustodyIssue captured)
    {
        if (captured != WindowsStableCustodyIssue.None || !RevalidateIdentities(acquisition.Identities))
        {
            return FailAndDispose(acquisition.Handles, captured == WindowsStableCustodyIssue.None
                ? WindowsStableCustodyIssue.Changed : captured);
        }
        var custody = new WindowsStablePathCustody(root, rootHandle, acquisition.Handles, acquisition.Files,
            acquisition.Identities, acquisition.Topology);
        return new(null, WindowsStableCustodyIssue.None) { Custody = custody };
    }

    private sealed record ExactEntryAcquisition(
        List<SafeFileHandle> Handles,
        Dictionary<string, HeldEntry> Files,
        List<(string Path, SafeFileHandle Handle)> Identities,
        Dictionary<string, string[]> Topology);
}
