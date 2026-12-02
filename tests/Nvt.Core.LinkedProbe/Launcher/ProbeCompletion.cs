// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.LinkedProbe.Launcher;

internal static class ProbeCompletion
{
    internal static async Task SignalAsync(string marker, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(marker, FileMode.CreateNew, FileAccess.Write, FileShare.Read,
            bufferSize: 4096, FileOptions.Asynchronous);
        await stream.WriteAsync("completed"u8.ToArray(), cancellationToken).ConfigureAwait(false);
    }
}
