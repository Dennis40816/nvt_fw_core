// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.InteropServices;

namespace Nvt.Core.TestSupport;

/// <summary>Compares Windows kernel objects. A closed handle value is handed out again, so a value alone proves nothing.</summary>
internal static class KernelObjects
{
    [DllImport("kernelbase.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CompareObjectHandles(IntPtr first, IntPtr second);
}
