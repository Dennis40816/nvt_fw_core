// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Globalization;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Xunit;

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

    internal static async Task AssertReaderReleasedAsync(AnonymousPipeServerStream pipe)
    {
        IOException error = await Assert.ThrowsAsync<IOException>(async () =>
            await pipe.WriteAsync(new byte[1], TestContext.Current.CancellationToken));
        // ERROR_BROKEN_PIPE and ERROR_NO_DATA both mean that the original reader is gone.
        Assert.True((error.HResult & 0xffff) is 109 or 232, error.Message);
    }

    internal static async Task AssertWriterReleasedAsync(AnonymousPipeServerStream pipe) =>
        Assert.Equal(0, await pipe.ReadAsync(new byte[1], TestContext.Current.CancellationToken).AsTask()
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

    internal static uint Flags(string handle)
    {
        if (!GetHandleInformation(new IntPtr(long.Parse(handle, CultureInfo.InvariantCulture)), out uint flags))
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
        return flags;
    }

    [DllImport("kernelbase.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CompareObjectHandles(IntPtr handle, SafeFileHandle original);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DuplicateHandle(
        IntPtr sourceProcess, IntPtr sourceHandle, IntPtr targetProcess, out SafeFileHandle targetHandle,
        uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint options);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetHandleInformation(IntPtr handle, out uint flags);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();
}
