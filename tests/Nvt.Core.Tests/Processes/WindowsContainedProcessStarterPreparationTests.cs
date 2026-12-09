// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Xunit;

namespace Nvt.Core.Tests.Processes;

/// <summary>Pins caller ownership when native handle-attribute preparation fails.</summary>
public sealed class WindowsContainedProcessStarterPreparationTests
{
    /// <summary>An empty native handle list fails after both allocations remain visible to the caller.</summary>
    [Fact]
    public void AttributeUpdateFailurePreservesCallerOwnedAllocations()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Skip("Native handle attributes require Windows.");
            return;
        }
        IntPtr attributeList = IntPtr.Zero;
        IntPtr handleList = IntPtr.Zero;
        try
        {
            Win32Exception failure = Assert.Throws<Win32Exception>(() =>
                InitializeHandleAttributes(null, [], ref attributeList, ref handleList));
            Assert.Equal(24, failure.NativeErrorCode);
            Assert.NotEqual(IntPtr.Zero, attributeList);
            Assert.NotEqual(IntPtr.Zero, handleList);
        }
        finally
        {
            if (attributeList != IntPtr.Zero)
            {
                DeleteProcThreadAttributeList(null, attributeList);
                Marshal.FreeHGlobal(attributeList);
            }
            if (handleList != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(handleList);
            }
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "InitializeHandleAttributes")]
    private static extern void InitializeHandleAttributes(
        [UnsafeAccessorType("Nvt.Core.Processes.WindowsContainedProcessStarter, Nvt.Core")] object? starter,
        List<SafeFileHandle> duplicates,
        ref IntPtr attributeList,
        ref IntPtr handleList);

    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "DeleteProcThreadAttributeList")]
    private static extern void DeleteProcThreadAttributeList(
        [UnsafeAccessorType("Nvt.Core.Processes.WindowsContainedProcessStarter, Nvt.Core")] object? starter,
        IntPtr attributeList);
}
