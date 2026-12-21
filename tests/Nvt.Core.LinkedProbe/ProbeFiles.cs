// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace Nvt.Core.LinkedProbe;

/// <summary>Writes the line-oriented markers observed by the parent tests.</summary>
internal static class ProbeFiles
{
    internal static async Task WriteLinesAsync(string path, IEnumerable<string> lines, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var writer = new StreamWriter(path);
        foreach (string line in lines)
        {
            await writer.WriteLineAsync(line.AsMemory(), cancellationToken).ConfigureAwait(false);
        }
    }
}
