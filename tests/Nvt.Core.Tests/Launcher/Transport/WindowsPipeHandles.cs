// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Globalization;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Nvt.Core.TestSupport;
using Xunit;
using static Nvt.Core.WindowsNativeMethods;

namespace Nvt.Core.Tests.Launcher.Transport;

internal static class WindowsPipeHandles
{
    internal static string DuplicateClient(AnonymousPipeServerStream pipe)
    {
        IntPtr source = new(long.Parse(pipe.GetClientHandleAsString(), NumberStyles.None, CultureInfo.InvariantCulture));
        return Duplicate(source);
    }

    internal static string Duplicate(IntPtr source)
    {
        IntPtr process = GetCurrentProcess();
        if (!DuplicateHandle(process, source, process, out SafeFileHandle duplicate, 0, true, 2))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
        string value = duplicate.DangerousGetHandle().ToInt64().ToString(CultureInfo.InvariantCulture);
        duplicate.SetHandleAsInvalid();
        duplicate.Dispose();
        return value;
    }

    internal static uint Flags(string handle)
    {
        if (!GetHandleInformation(new IntPtr(long.Parse(handle, CultureInfo.InvariantCulture)), out uint flags))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
        return flags;
    }

    internal static bool IsOpen(string handle) =>
        GetHandleInformation(new IntPtr(long.Parse(handle, CultureInfo.InvariantCulture)), out _);

    // Windows hands a closed handle value out again at once, so "is this value open" proves nothing after a close.
    // The source stays open for the comparison and tells the original object from a later one with the same value.
    internal static bool Names(string handle, IntPtr source)
    {
        Assert.True(GetHandleInformation(source, out _), "The comparison source must still be open.");
        return KernelObjects.CompareObjectHandles(new IntPtr(long.Parse(handle, CultureInfo.InvariantCulture)), source);
    }

    internal static IntPtr ClientHandle(AnonymousPipeServerStream pipe) =>
        new(long.Parse(pipe.GetClientHandleAsString(), NumberStyles.None, CultureInfo.InvariantCulture));

    // A non-inheritable second handle, for a test that does not own the source. It keeps the object open.
    internal static SafeFileHandle Retain(string handle)
    {
        IntPtr process = GetCurrentProcess();
        IntPtr source = new(long.Parse(handle, CultureInfo.InvariantCulture));
        return DuplicateHandle(process, source, process, out SafeFileHandle duplicate, 0, false, 2)
            ? duplicate
            : throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DuplicateHandle(
        IntPtr sourceProcess, IntPtr sourceHandle, IntPtr targetProcess, out SafeFileHandle targetHandle,
        uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint options);

    internal static bool GetHandleInformation(IntPtr handle, out uint flags) =>
        WindowsNativeMethods.GetHandleInformation(handle, out flags);
}
