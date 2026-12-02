// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.IO.Pipes;

namespace Nvt.Core.Launcher.Transport;

/// <summary>Releases local client handles after anonymous pipe inheritance.</summary>
internal static class AnonymousPipeCleanup
{
    /// <summary>Closes the local client handle, tolerating I/O and invalid-operation failures.</summary>
    /// <param name="pipe">The server that owns the local client handle.</param>
    internal static void DisposeLocalClientHandle(AnonymousPipeServerStream pipe)
    {
        try
        {
            pipe.DisposeLocalCopyOfClientHandle();
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
        }
    }
}
