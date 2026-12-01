// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.InteropServices;

// The Windows load flags do not apply elsewhere. Without AssemblyDirectory the runtime does not probe the assembly
// folder there either; System.Native still resolves from the runtime's own native directories.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
