// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using Microsoft.Win32.SafeHandles;

namespace Nvt.Core.Files.Windows;

/// <summary>Opens Windows handles and reads their identity and attributes with the stable path custody rules.</summary>
/// <remarks>Windows only. On other platforms the native calls throw <see cref="DllNotFoundException"/> or <see cref="EntryPointNotFoundException"/>.</remarks>
public static class WindowsFileHandles
{
    /// <summary>Opens a Windows file or directory with zero desired access and read, write and delete sharing.</summary>
    /// <returns>A caller-owned handle. On failure it is invalid and <paramref name="nativeError"/> holds the Win32 error.</returns>
    public static SafeFileHandle OpenIdentityHandle(string path, out int nativeError) =>
        WindowsStablePathCustody.OpenIdentityHandle(path, out nativeError);

    /// <summary>Reads the volume serial number and file ID from a borrowed Windows handle, preserving the Win32 error on failure.</summary>
    public static bool TryGetIdentity(SafeFileHandle handle, out WindowsStablePathIdentity identity, out int nativeError) =>
        WindowsStablePathCustody.TryGetIdentity(handle, out identity, out nativeError);

    /// <summary>Reads attributes from a borrowed Windows handle and returns the Win32 error on failure.</summary>
    public static bool TryGetAttributes(SafeFileHandle handle, out FileAttributes attributes, out int nativeError) =>
        WindowsStablePathCustody.TryGetAttributes(handle, out attributes, out nativeError);

    /// <summary>Opens or creates one child of a Windows directory using native access, sharing, options and disposition flags.</summary>
    /// <remarks>
    /// The four flag values are passed unchanged to <c>NtCreateFile</c>. <paramref name="name"/> must be one path component.
    /// Another name returns <c>STATUS_OBJECT_NAME_INVALID</c> (0xC0000033) with an invalid handle and makes no native call.
    /// </remarks>
    /// <returns>The raw NTSTATUS. The caller retains the parent and must dispose the returned handle even on failure.</returns>
    public static int CreateRelative(
        SafeFileHandle parent,
        string name,
        uint desiredAccess,
        uint shareAccess,
        uint createOptions,
        uint createDisposition,
        out SafeFileHandle handle) =>
        WindowsStablePathCustody.CreateRelative(
            parent, name, desiredAccess, shareAccess, createOptions, createDisposition, out handle);
}
