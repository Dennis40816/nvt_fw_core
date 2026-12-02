// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Globalization;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Nvt.Core.TestSupport;

internal static class WindowsPipeHandles
{
    internal static string DuplicateClient(AnonymousPipeServerStream pipe)
    {
        IntPtr source = new(long.Parse(pipe.GetClientHandleAsString(), NumberStyles.None, CultureInfo.InvariantCulture));
        return Duplicate(source);
    }

    internal static string Duplicate(IntPtr source)
    {
        using SafeFileHandle duplicate = DuplicateOwned(source, inheritable: true);
        string value = duplicate.DangerousGetHandle().ToInt64().ToString(CultureInfo.InvariantCulture);
        duplicate.SetHandleAsInvalid();
        return value;
    }

    // A retained reference identifies the original object even when its old handle number is reused.
    internal static SafeFileHandle Retain(string handle) =>
        DuplicateOwned(new IntPtr(long.Parse(handle, CultureInfo.InvariantCulture)), inheritable: false);

    internal static bool IsSameObject(string handle, SafeFileHandle original) =>
        CompareObjectHandles(new IntPtr(long.Parse(handle, CultureInfo.InvariantCulture)), original);

    private static SafeFileHandle DuplicateOwned(IntPtr source, bool inheritable)
    {
        IntPtr process = GetCurrentProcess();
        if (!DuplicateHandle(process, source, process, out SafeFileHandle duplicate, 0, inheritable, 2))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
        return duplicate;
    }

    internal static uint Flags(string handle)
    {
        if (!GetHandleInformation(new IntPtr(long.Parse(handle, CultureInfo.InvariantCulture)), out uint flags))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
        return flags;
    }

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernelbase.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CompareObjectHandles(IntPtr handle, SafeFileHandle original);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DuplicateHandle(
        IntPtr sourceProcess, IntPtr sourceHandle, IntPtr targetProcess, out SafeFileHandle targetHandle,
        uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint options);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetHandleInformation(IntPtr handle, out uint flags);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();
}
