// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Microsoft.Win32.SafeHandles;

namespace Nvt.Core.Files.Windows;

internal sealed partial class WindowsStablePathCustody
{
    private sealed class DeleteAcquisition
    {
        private bool _ownershipTransferred;

        internal List<SafeFileHandle> Handles { get; } = [];
        internal Dictionary<string, HeldEntry> Files { get; } = new(PathComparer);
        internal List<(string Path, SafeFileHandle Handle)> Identities { get; } = [];
        internal Dictionary<string, string[]> Topology { get; } = new(PathComparer);
        internal SafeFileHandle ParentHandle { get; private set; } = null!;

        internal WindowsStableCustodyResult? OpenAncestors(string volumeRoot, string parent)
        {
            WindowsStableCustodyIssue issue = OpenAncestorChain(
                volumeRoot, parent, Handles, Identities, out SafeFileHandle? parentHandle);
            if (issue != WindowsStableCustodyIssue.None || parentHandle is null)
            {
                return WindowsStableCustodyResult.Failure(issue);
            }
            ParentHandle = parentHandle;
            return null;
        }

        internal WindowsStableCustodyResult Complete(
            string root, SafeFileHandle rootHandle, WindowsStableCustodyIssue captured)
        {
            if (captured != WindowsStableCustodyIssue.None || !RevalidateIdentities(Identities))
            {
                return FailAndDispose(Handles, captured == WindowsStableCustodyIssue.None
                    ? WindowsStableCustodyIssue.Changed : captured);
            }
            WindowsStableCustodyResult result = new(Custody: null, WindowsStableCustodyIssue.None)
            {
                Custody = new WindowsStablePathCustody(root, rootHandle, Handles, Files, Identities, Topology),
            };
            _ownershipTransferred = result.IsAcquired;
            return result;
        }

        internal WindowsStableCustodyResult Fail(Exception exception)
        {
            return FailAndDispose(Handles, exception is UnauthorizedAccessException
                ? WindowsStableCustodyIssue.AccessDenied
                : WindowsStableCustodyIssue.Unavailable);
        }

        internal void ReleaseUntransferred()
        {
            if (!_ownershipTransferred)
            {
                DisposeHandles(Handles);
            }
        }
    }
}
