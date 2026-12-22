// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media.Imaging;

namespace Nvt.Core.Avalonia.Tests.Testing;

/// <summary>Reads raw four-byte pixels without changing their channel order.</summary>
internal static class CapturedFramePixels
{
    internal static byte[] Read(Bitmap frame, PixelRect? region = null)
    {
        PixelRect source = region ?? new PixelRect(frame.PixelSize);
        int stride = source.Width * 4;
        var pixels = new byte[stride * source.Height];
        GCHandle pinned = GCHandle.Alloc(pixels, GCHandleType.Pinned);
        try { frame.CopyPixels(source, pinned.AddrOfPinnedObject(), pixels.Length, stride); }
        finally { pinned.Free(); }
        return pixels;
    }
}
