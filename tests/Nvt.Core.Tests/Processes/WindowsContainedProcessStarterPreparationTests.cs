// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Nvt.Core.Processes;
using Xunit;

namespace Nvt.Core.Tests.Processes;

/// <summary>Pins caller ownership when native handle-attribute preparation fails.</summary>
public sealed class WindowsContainedProcessStarterPreparationTests
{
    /// <summary>An empty native handle list fails after both allocations remain visible to the caller.</summary>
    /// <remarks>The platform attribute covers the call inside the assertion lambda, which the runtime guard cannot.</remarks>
    [Fact]
    [SupportedOSPlatform("windows")]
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
                WindowsContainedProcessStarter.InitializeHandleAttributes([], ref attributeList, ref handleList));
            Assert.Equal(24, failure.NativeErrorCode);
            Assert.NotEqual(IntPtr.Zero, attributeList);
            Assert.NotEqual(IntPtr.Zero, handleList);
        }
        finally
        {
            if (attributeList != IntPtr.Zero)
            {
                WindowsContainedProcessStarter.ReleaseAttributeList(attributeList);
            }
            if (handleList != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(handleList);
            }
        }
    }
}
