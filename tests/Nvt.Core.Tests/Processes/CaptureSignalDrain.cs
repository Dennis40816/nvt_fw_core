// Copyright (c) 2026 Dennis Liu. All rights reserved.

using Nvt.Core.Processes;

namespace Nvt.Core.Tests.Processes;

/// <summary>Drains process output and reports when the production drain has retained an expected text.</summary>
internal static class CaptureSignalDrain
{
    internal static async Task<BoundedProcessOutput> DrainWithCaptureSignalAsync(
        TextReader reader, string expected, TaskCompletionSource captured, CancellationToken stop)
    {
        using var observed = new CaptureSignalReader(reader, expected, captured);
        return await ExternalProcessRunnerSeams.Production.Drain(observed, stop).ConfigureAwait(false);
    }

    /// <summary>Signals on the read after the expected text, once the production drain has retained that text.</summary>
    private sealed class CaptureSignalReader(TextReader reader, string expected, TaskCompletionSource captured) : TextReader
    {
        // Only the dedicated production reader thread accesses these fields.
        private string _tail = string.Empty;
        private bool _matched;

        /// <inheritdoc/>
        public override int Read(char[] buffer, int index, int count)
        {
            if (_matched)
            {
                _ = captured.TrySetResult();
            }

            int read = reader.Read(buffer, index, count);
            string text = string.Concat(_tail, new string(buffer, index, read));
            _matched |= text.Contains(expected, StringComparison.Ordinal);
            _tail = text.Length <= expected.Length ? text : text[^expected.Length..];
            return read;
        }
    }
}
