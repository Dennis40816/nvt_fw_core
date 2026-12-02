// Copyright (c) 2026 Dennis Liu
// SPDX-License-Identifier: MIT

using System.Globalization;

namespace Nvt.Core.TestSupport;

/// <summary>Waits for a marker file that a fixture process fills with its process identifier.</summary>
internal static class ProcessMarkerWaiter
{
    /// <summary>Polls the marker until it holds an invariant process identifier, for at most five seconds.</summary>
    /// <param name="marker">The marker file path.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The process identifier in the marker.</returns>
    /// <exception cref="InvalidOperationException">The marker is not readable before the deadline.</exception>
    /// <exception cref="OperationCanceledException">The token was canceled.</exception>
    internal static async Task<int> WaitAsync(string marker, CancellationToken cancellationToken)
    {
        long startTimestamp = TimeProvider.System.GetTimestamp();
        while (TimeProvider.System.GetElapsedTime(startTimestamp) < TimeSpan.FromMilliseconds(5_000))
        {
            try
            {
                if (File.Exists(marker) && int.TryParse(await TestFiles.ReadAllTextAsync(marker,
                    cancellationToken), NumberStyles.None, CultureInfo.InvariantCulture, out int id))
                {
                    return id;
                }
            }
            catch (IOException) { }
            await Task.Delay(TimeSpan.FromMilliseconds(10), TimeProvider.System, cancellationToken);
        }
        throw new InvalidOperationException("Process marker was not readable before its deadline.");
    }
}
